using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Core.Travel;
using Weibel.Evals.Judging;
using Weibel.Evals.Results;
using Weibel.Evals.Scenarios;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Running;

/// <summary>What an eval run covers (AK-10.1).</summary>
public sealed record EvalOptions(EvalSuite Suite, EvalMode Mode, RunVariant Variant, int Repeat = 1);

/// <summary>
/// Runs scenarios one after another through the same workflow as <c>weibel brief</c> (AK-10.1): intake against the
/// scenario's clock, the MCP servers of the mode, the variant, the approval by the scenario's policy; then the checks.
/// Runs are stored apart from the CLI's, under <c>WEIBEL_DATA_DIR/evals</c>.
/// </summary>
public sealed class EvalRunner(WeibelConfiguration configuration, EvalSettings settings, EvalServices services)
{
    private readonly Dictionary<string, string> lastVersions = new(StringComparer.Ordinal);

    public RunStore Store { get; } = new(Path.Combine(configuration.Data.DataDirectory, "evals"));

    /// <summary>The Markdown last shown for approval, per run id.</summary>
    public IReadOnlyDictionary<string, string> LastVersions => lastVersions;

    public async Task<IReadOnlyList<ScenarioResult>> RunAsync(IReadOnlyList<Scenario> scenarios, EvalOptions options, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);
        using var telemetry = services.StartTelemetry(configuration.Telemetry);
        using var misses = new FixtureMissCounter();
        if (options.Mode == EvalMode.Live)
        {
            await WarmUpAsync(output, cancellationToken);
        }

        var results = new List<ScenarioResult>();
        foreach (var scenario in scenarios)
        {
            for (var repetition = 1; repetition <= options.Repeat; repetition++)
            {
                var result = await RunScenarioAsync(scenario, repetition, options, misses, cancellationToken);
                results.Add(result);
                await output.WriteLineAsync(Line(result, options.Repeat));
            }
        }

        return results;
    }

    public async Task<ScenarioResult> RunScenarioAsync(Scenario scenario, int repetition, EvalOptions options, FixtureMissCounter misses, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(misses);
        if (options.Mode == EvalMode.Live && scenario.RecordedOnly)
        {
            return new ScenarioResult(scenario.Id, repetition, ScenarioResult.SkippedStatus, "Injection und Ausfall nur im Modus recorded", false, []);
        }

        // Every scenario run is a trace of its own.
        Activity.Current = null;
        using var activity = WeibelTelemetry.Source.StartActivity("weibel.eval.scenario");
        activity?.SetTag("weibel.eval.scenario", scenario.Id);
        activity?.SetTag("weibel.eval.repetition", repetition);
        activity?.SetTag("weibel.eval.mode", options.Mode.ToString().ToLowerInvariant());
        activity?.SetTag("weibel.eval.variant", options.Variant.Name());
        var traceId = activity?.TraceId.ToString();

        var intake = new Intake(FixedTimeProvider.Parse(scenario.Now), configuration.Workflow).Validate(scenario.Request);
        var observation = new RunObservation(intake);
        if (intake.Request is not { } request)
        {
            return Finish(scenario, repetition, observation, traceId, ScenarioResult.IntakeRejectedStatus, string.Join(" ", intake.Errors));
        }

        if (options.Mode == EvalMode.Recorded && scenario.Fixtures is null)
        {
            return Finish(scenario, repetition, observation, traceId, RunStatus.Failed.ToString(), "Szenario ohne Fixture-Set im Modus recorded");
        }

        var config = Configuration(scenario, options.Mode);
        var mcp = config.McpSettings;
        var startMisses = misses.Count;
        var (parlament, parlamentError) = await TryConnectAsync(mcp, mcp.Parlament, cancellationToken);
        var (perron, perronError) = await TryConnectAsync(mcp, mcp.Perron, cancellationToken);
        await using (parlament)
        await using (perron)
        {
            if (parlament is null && perron is null)
            {
                return Finish(scenario, repetition, observation, traceId, RunStatus.Failed.ToString(), $"Beide Server nicht erreichbar: {parlamentError} {perronError}");
            }

            RunState? state = null;
            var prompt = new PolicyPrompt(scenario.ApprovalPolicy, Store);
            var run = new RunServices(config, new RunBudget(config.Budget), services.Backends(scenario))
            {
                ParlamentTools = parlament?.Select(McpSettings.ParlamentTools),
                PerronTools = perron?.Select(McpSettings.PerronTools),
                ParlamentError = parlamentError,
                PerronError = perronError,
                Variant = options.Variant,
                OnApprovalRequested = current => state = current,
                Surface = RunSurface.Eval,
            };
            var runId = RunId.New(TimeProvider.System);
            var result = await new BriefingRunner(Store, TimeProvider.System).StartAsync(runId, request, run, prompt, traceId, cancellationToken);
            activity?.SetTag("weibel.run_id", runId.Value);
            var (reference, missing) = !scenario.Has(CheckTypes.TravelCheck) ? (null, null)
                : options.Mode == EvalMode.Live ? await TravelReferenceAsync(perron, request, cancellationToken)
                : (scenario.ExpectedTravel, scenario.ExpectedTravel is null ? "Szenario ohne expected_travel" : null);
            observation = observation with
            {
                Result = result,
                Record = await Store.LoadAsync(runId, cancellationToken),
                State = state,
                Versions = prompt.Versions,
                OutputBeforeApproval = prompt.OutputBeforeApproval,
                OutputAtEnd = PolicyPrompt.HasOutput(Store, runId),
                PolicyExhausted = prompt.Exhausted,
                FixtureMisses = misses.Count - startMisses,
                TravelReference = reference,
                TravelReferenceMissing = missing,
            };
            if (prompt.Versions.Count > 0)
            {
                lastVersions[runId.Value] = prompt.Versions[^1];
            }

            observation = await JudgeAsync(scenario, request, observation, cancellationToken);
            var message = prompt.Exhausted ? "Freigabe-Policy aufgebraucht, Lauf wartet" : result.Message;
            return Finish(scenario, repetition, observation, traceId, result.Status.ToString(), message);
        }
    }

    /// <summary>The configuration of a scenario run: the mocks with the scenario's fixture set, or the real servers; no recording.</summary>
    public WeibelConfiguration Configuration(Scenario scenario, EvalMode mode)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var mcp = configuration.Mcp;
        return configuration with
        {
            Mcp = new McpOptions
            {
                ParlamentUrl = mode == EvalMode.Recorded ? EvalSettings.ForSet(settings.ParlamentMock, scenario.Fixtures!).ToString() : mcp.ParlamentUrl,
                PerronUrl = mode == EvalMode.Recorded ? EvalSettings.ForSet(settings.PerronMock, scenario.Fixtures!).ToString() : mcp.PerronUrl,
                TimeoutSeconds = mcp.TimeoutSeconds,
                RecordDirectory = null,
            },
        };
    }

    private ScenarioResult Finish(Scenario scenario, int repetition, RunObservation run, string? traceId, string status, string? message)
    {
        var checks = Checks.Evaluate(scenario, run, configuration.Budget);
        var usage = run.Record?.Usage;
        var lastCheck = run.State?.FactChecks.LastOrDefault();
        var passed = !run.PolicyExhausted && checks.All(check => check.Outcome != CheckOutcome.Failed) && checks.Any(check => check.Outcome == CheckOutcome.Passed);
        return new ScenarioResult(
            scenario.Id,
            repetition,
            JsonNamingPolicy.SnakeCaseLower.ConvertName(status),
            message,
            passed,
            checks,
            run.Result?.RunId.Value,
            traceId,
            run.Record?.Rejections ?? 0,
            run.State?.FactChecks.Sum(check => Math.Max(0, check.Rounds.Count - 1)) ?? 0,
            usage?.LlmCalls ?? 0,
            usage?.InputTokens ?? 0,
            usage?.OutputTokens ?? 0,
            usage?.CostUsd ?? 0,
            Math.Round(run.Record?.ActiveSeconds ?? 0, 3),
            run.FixtureMisses,
            run.Result?.Status == RunStatus.BudgetExceeded,
            lastCheck?.CitationValidityBeforeCleanup,
            lastCheck?.CitationValidityAfterCleanup,
            run.State?.Checked.Travel?.Recommended is { } recommended ? new ExpectedTravel(recommended.Departure, recommended.Arrival) : null,
            run.TravelReference,
            run.Judge);
    }

    /// <summary>The verdict of the judge on the last version shown, for scenarios with the check <c>judge</c>.</summary>
    private async Task<RunObservation> JudgeAsync(Scenario scenario, BriefingRequest request, RunObservation run, CancellationToken cancellationToken)
    {
        if (scenario.Checks.FirstOrDefault(check => check.Type == CheckTypes.Judge) is not { } check)
        {
            return run;
        }

        if (run.State is not { } state || !state.Checked.Briefing.Sentences.Any())
        {
            return run with { JudgeMissing = "keine Sätze zum Beurteilen" };
        }

        try
        {
            var verdict = await new Judge(configuration, services.JudgeBackend()).RunAsync(check.Rubric ?? "", request, state.Checked.Briefing, state.Sources, cancellationToken);
            return run with { Judge = verdict };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return run with { JudgeMissing = $"Judge gescheitert: {exception.Message}" };
        }
    }

    /// <summary>
    /// The reference of <c>travel_check</c> in the mode <c>live</c> (plan.md, section 8): right after the run, Perron's
    /// connections arriving by appointment minus buffer, read with the same parser as the run; the one leaving last.
    /// </summary>
    private static async Task<(ExpectedTravel? Reference, string? Missing)> TravelReferenceAsync(McpToolSource? perron, BriefingRequest request, CancellationToken cancellationToken)
    {
        if (perron?.Select("plan_trip").OfType<AIFunction>().FirstOrDefault() is not { } planTrip)
        {
            return (null, "Perron für die Referenzabfrage nicht erreichbar");
        }

        using var activity = WeibelTelemetry.Source.StartActivity("weibel.eval.travel_reference");
        var log = new TravelLog();
        var arguments = new AIFunctionArguments
        {
            ["from"] = request.From,
            ["to"] = request.To,
            ["datetime"] = SwissTime.ToSwiss(request.ArriveBy).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
            ["time_is"] = "arrival",
        };
        try
        {
            await new TravelLoggingTool(planTrip, log).InvokeAsync(arguments, cancellationToken);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return (null, $"Referenzabfrage gescheitert: {exception.Message}");
        }

        var latest = log.Connections.Select(item => item.Connection).Where(connection => connection.Arrival <= request.ArriveBy).MaxBy(connection => connection.Departure);
        activity?.SetTag("weibel.eval.travel_reference", latest is null ? null : $"{latest.Departure:O} {latest.Arrival:O}");
        return latest is null ? (null, "Referenzabfrage ohne rechtzeitige Verbindung") : (new ExpectedTravel(latest.Departure, latest.Arrival), null);
    }

    private async Task<(McpToolSource? Source, string? Error)> TryConnectAsync(McpSettings mcp, McpServerDefinition server, CancellationToken cancellationToken)
    {
        try
        {
            return (await McpToolSource.ConnectAsync(server, mcp.Timeout, null, services.McpHttp(server), cancellationToken), null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            var message = exception.Message.TrimEnd();
            return (null, message.EndsWith('.') ? message : message + ".");
        }
    }

    /// <summary>The embedding model of Parlament-RAG loads at the first search (plan.md, section 3): one search before the first run.</summary>
    private async Task WarmUpAsync(TextWriter output, CancellationToken cancellationToken)
    {
        var mcp = configuration.McpSettings;
        var (parlament, error) = await TryConnectAsync(mcp, mcp.Parlament, cancellationToken);
        await using (parlament)
        {
            if (parlament?.Select("search_debates").OfType<AIFunction>().FirstOrDefault() is not { } search)
            {
                await output.WriteLineAsync($"Aufwärmen von {mcp.Parlament.DisplayName} nicht möglich: {error ?? "search_debates fehlt."}");
                return;
            }

            await search.InvokeAsync(new AIFunctionArguments { ["query"] = "Bahninfrastruktur", ["limit"] = 1 }, cancellationToken);
            await output.WriteLineAsync($"{mcp.Parlament.DisplayName} aufgewärmt.");
        }
    }

    private static string Line(ScenarioResult result, int repeat)
    {
        var name = repeat > 1 ? $"{result.Scenario} #{result.Repetition}" : result.Scenario;
        var verdict = result.Counted ? (result.Passed ? "bestanden" : "nicht bestanden") : "übersprungen";
        var failed = result.Checks.Where(check => check.Outcome == CheckOutcome.Failed).Select(check => $"{check.Type}: {check.Detail}");
        var detail = string.Join("; ", failed.Prepend(result.Passed ? null : result.Message).Where(text => !string.IsNullOrWhiteSpace(text)));
        return string.Create(CultureInfo.InvariantCulture, $"{name,-12} {verdict,-16} {result.Status,-16} {result.LlmCalls,3} Aufrufe {result.CostUsd,6:0.00} USD {result.DurationSeconds,6:0.0} s")
            + (detail.Length > 0 ? $"  {detail}" : "");
    }
}
