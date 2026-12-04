using System.CommandLine;
using System.Globalization;

using Microsoft.Extensions.Configuration;

using Weibel.Core;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Evals.Results;
using Weibel.Evals.Running;
using Weibel.Evals.Scenarios;
using Weibel.Workflow.Runs;

namespace Weibel.Evals;

/// <summary>
/// <c>Weibel.Evals --suite smoke|full|test --mode recorded|live --variant … [--repeat n] [--dry-run]</c> (AK-10.1 to
/// AK-10.3), and <c>Weibel.Evals report --suite … --mode …</c> (task 3.5).
/// </summary>
public static class EvalCommand
{
    public const int Ok = 0;
    public const int Error = 1;

    public static async Task<int> RunAsync(
        string[] args, TextWriter output, TextWriter error, IConfiguration configuration, EvalServices services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(error);
        var suite = new Option<string>("--suite") { Description = "smoke (Szenarien mit Tag smoke), full (alle von dev) oder test (zurückgehaltenes Test-Set).", DefaultValueFactory = _ => "smoke" };
        suite.AcceptOnlyFromAmong("smoke", "full", "test");
        var mode = new Option<string>("--mode") { Description = "recorded (Mock-Server mit Fixtures) oder live (echte Server).", DefaultValueFactory = _ => "recorded" };
        mode.AcceptOnlyFromAmong("recorded", "live");
        var variant = new Option<string>("--variant") { Description = "workflow, workflow-no-reviewer oder single-agent.", DefaultValueFactory = _ => "workflow" };
        variant.AcceptOnlyFromAmong(Enum.GetValues<RunVariant>().Select(item => item.Name()).ToArray());
        var repeat = new Option<int>("--repeat") { Description = "Wiederholungen pro Szenario (1 bis 10).", DefaultValueFactory = _ => 1 };
        var dryRun = new Option<bool>("--dry-run") { Description = "Kosten schätzen, ohne LLM-Aufruf." };
        var report = new Command("report", "Vergleicht den neuesten Lauf jeder Variante einer Suite und eines Modus, ohne LLM-Aufruf.") { suite, mode };
        report.SetAction((result, token) => ReportAsync(Suite(result.GetValue(suite)), result.GetValue(mode) == "live" ? EvalMode.Live : EvalMode.Recorded, output, error, configuration));
        var root = new RootCommand("Weibel.Evals: Szenario-Evals der Varianten von Weibel (plan.md, Abschnitt 8).") { suite, mode, variant, repeat, dryRun, report };
        root.SetAction((result, token) =>
        {
            RunVariants.TryParse(result.GetValue(variant), out var parsed);
            var options = new EvalOptions(
                Suite(result.GetValue(suite)),
                result.GetValue(mode) == "live" ? EvalMode.Live : EvalMode.Recorded,
                parsed,
                result.GetValue(repeat));
            return ExecuteAsync(options, result.GetValue(dryRun), output, error, configuration, services, token);
        });

        var parseResult = root.Parse(args);
        if (parseResult.Errors.Count > 0)
        {
            foreach (var parseError in parseResult.Errors)
            {
                await error.WriteLineAsync(parseError.Message);
            }

            await error.WriteLineAsync("Hilfe mit --help.");
            return Error;
        }

        return await parseResult.InvokeAsync(new InvocationConfiguration { Output = output, Error = error }, cancellationToken);
    }

    private static EvalSuite Suite(string? name) => name switch
    {
        "full" => EvalSuite.Full,
        "test" => EvalSuite.Test,
        _ => EvalSuite.Smoke,
    };

    /// <summary>Writes <c>report-&lt;suite&gt;-&lt;mode&gt;.md</c> from the newest eval run of each variant.</summary>
    public static async Task<int> ReportAsync(EvalSuite suite, EvalMode mode, TextWriter output, TextWriter error, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        EvalSettings settings;
        IReadOnlyList<Scenario> scenarios;
        try
        {
            settings = EvalSettings.Load(configuration);
            scenarios = ScenarioSet.Select(ScenarioSet.Load(Path.Combine(settings.ScenariosDirectory, ScenarioSet.FileOf(suite))), suite);
        }
        catch (Exception exception) when (exception is WeibelConfigurationException or InvalidDataException or IOException)
        {
            await error.WriteLineAsync($"Konfiguration oder Szenarien ungültig: {exception.Message}");
            return Error;
        }

        var suiteName = suite.ToString().ToLowerInvariant();
        var modeName = mode.ToString().ToLowerInvariant();
        var store = new ResultStore(settings.ResultsDirectory);
        var runs = Report.Variants.ToDictionary(variant => variant, variant => store.Previous(ResultStore.Series(suiteName, modeName, variant)));
        if (runs.Values.All(run => run is null))
        {
            await error.WriteLineAsync($"Keine Ergebnisse für Suite {suiteName} im Modus {modeName}.");
            return Error;
        }

        var path = store.WriteReport(suiteName, modeName, Report.Render(suiteName, modeName, runs, scenarios));
        await output.WriteLineAsync($"Report: {path}");
        return Ok;
    }

    public static async Task<int> ExecuteAsync(
        EvalOptions options, bool dryRun, TextWriter output, TextWriter error, IConfiguration configuration, EvalServices services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(services);
        if (options.Repeat is < 1 or > 10)
        {
            await error.WriteLineAsync("--repeat muss zwischen 1 und 10 liegen.");
            return Error;
        }

        WeibelConfiguration config;
        EvalSettings settings;
        IReadOnlyList<Scenario> scenarios;
        try
        {
            config = WeibelConfiguration.Load(configuration);
            settings = EvalSettings.Load(configuration);
            scenarios = ScenarioSet.Select(ScenarioSet.Load(Path.Combine(settings.ScenariosDirectory, ScenarioSet.FileOf(options.Suite))), options.Suite);
        }
        catch (Exception exception) when (exception is WeibelConfigurationException or InvalidDataException or IOException)
        {
            await error.WriteLineAsync("Konfiguration oder Szenarien ungültig:");
            foreach (var line in exception.Message.Split(Environment.NewLine))
            {
                await error.WriteLineAsync($"  {line}");
            }

            return Error;
        }

        var suiteName = options.Suite.ToString().ToLowerInvariant();
        var modeName = options.Mode.ToString().ToLowerInvariant();
        var series = ResultStore.Series(suiteName, modeName, options.Variant.Name());
        var store = new ResultStore(settings.ResultsDirectory);
        await output.WriteLineAsync($"Suite {suiteName} ({scenarios.Count} Szenarien) · Modus {modeName} · Variante {options.Variant.Name()} · Backend {config.Llm.Backend}");
        var models = Models(config, options.Variant);
        if (models.Where(model => model.Key != "judge").Any(model => model.Value == config.Models.Judge))
        {
            await output.WriteLineAsync($"Warnung: Der Judge ({config.Models.Judge}) verwendet dasselbe Modell wie eine Rolle (plan.md, Abschnitt 8: anderes Modell als die Rollen).");
        }

        if (dryRun)
        {
            var estimate = CostEstimate.Create(scenarios, options.Variant, options.Mode, options.Repeat, store.Previous(series), config.Budget);
            await output.WriteAsync(estimate.Render());
            return Ok;
        }

        var started = services.Clock.GetUtcNow();
        var runner = new EvalRunner(config, settings, services);
        var runs = await runner.RunAsync(scenarios, options, output, cancellationToken);
        var id = SwissTime.Now(services.Clock).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var results = new EvalResults(
            id,
            suiteName,
            modeName,
            options.Variant.Name(),
            config.Llm.Backend,
            models,
            config.Budget.MaxCostUsd,
            config.Budget.MaxLlmCalls,
            options.Repeat,
            started,
            services.Clock.GetUtcNow(),
            runs,
            Summaries.Summarize(runs));
        if (store.Previous(series, except: id) is { } previous)
        {
            results = results with { Comparison = Summaries.Compare(results, previous) };
        }

        var directory = store.Write(results, Briefings(runner, runs));
        var summary = results.Summary;
        await output.WriteLineAsync(string.Create(
            CultureInfo.InvariantCulture,
            $"Bestanden {summary.Passed} von {summary.Runs} · {summary.CostUsd:0.00} USD · {summary.LlmCalls} LLM-Aufrufe · Latenz p50 {summary.LatencyP50Seconds:0.0} s"));
        if (results.Comparison is { } comparison)
        {
            await output.WriteLineAsync(string.Create(
                CultureInfo.InvariantCulture,
                $"Gegenüber {comparison.Previous}: Erfolgsquote {comparison.SuccessRateDelta * 100:+0;-0;0} Prozentpunkte, Kosten pro Lauf {comparison.CostPerRunDeltaUsd:+0.00;-0.00;0.00} USD, {comparison.Changes.Count} Szenario(s) verändert."));
        }

        await output.WriteLineAsync($"Ergebnisse: {directory}");
        return Ok;
    }

    /// <summary>The models of the roles the variant uses (plan.md, section 1).</summary>
    private static Dictionary<string, string> Models(WeibelConfiguration config, RunVariant variant)
    {
        var models = config.Models;
        Dictionary<string, string> roles = variant switch
        {
            RunVariant.SingleAgent => new() { ["single"] = models.Single },
            RunVariant.WorkflowNoReviewer => new() { ["research"] = models.Research, ["travel"] = models.Travel, ["author"] = models.Author },
            _ => new() { ["research"] = models.Research, ["travel"] = models.Travel, ["author"] = models.Author, ["reviewer"] = models.Reviewer },
        };
        roles["judge"] = models.Judge;
        return roles;
    }

    /// <summary>The last version shown of every run, for the hand check of the judge (task 3.4).</summary>
    private static Dictionary<string, string> Briefings(EvalRunner runner, IReadOnlyList<ScenarioResult> runs) =>
        runs.Where(run => run.RunId is not null && runner.LastVersions.ContainsKey(run.RunId))
            .ToDictionary(run => $"{run.Scenario}-{run.Repetition}", run => runner.LastVersions[run.RunId!]);
}
