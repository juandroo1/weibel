using System.Diagnostics;
using System.Globalization;

using Microsoft.Extensions.Configuration;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Cli;

/// <summary><c>weibel brief</c>, <c>resume</c> and <c>runs</c> (AK-1.3, AK-6.1 to AK-6.4, AK-8.2).</summary>
public sealed class RunCommands(IConfiguration configuration, CliServices services)
{
    /// <summary>Checks the request, starts a run and asks for approval (or leaves it waiting with <paramref name="noWait"/>).</summary>
    public async Task<int> BriefAsync(BriefingInput input, bool noWait, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (await CliConfiguration.LoadAsync(configuration, error) is not { } config)
        {
            return ExitCodes.Error;
        }

        var intake = new Intake(services.Clock, config.Workflow).Validate(input);
        if (intake.Request is not { } request)
        {
            await error.WriteLineAsync("Anfrage ungültig:");
            foreach (var line in intake.Errors)
            {
                await error.WriteLineAsync($"  {line}");
            }

            return ExitCodes.Error;
        }

        using var telemetry = services.StartTelemetry(config.Telemetry);
        var runId = RunId.New(services.Clock);
        RunResult result;
        using (var activity = WeibelTelemetry.Source.StartActivity("weibel.brief"))
        {
            activity?.SetTag("weibel.run_id", runId.Value);
            var settings = config.McpSettings;
            // AK-8.3: one server missing is a partial result with a note; without both there is nothing to brief.
            var (parlament, parlamentError) = await TryConnectAsync(settings, settings.Parlament, cancellationToken);
            var (perron, perronError) = await TryConnectAsync(settings, settings.Perron, cancellationToken);
            if (parlament is null && perron is null)
            {
                await error.WriteLineAsync($"{settings.Parlament.DisplayName} nicht erreichbar: {parlamentError}");
                await error.WriteLineAsync($"{settings.Perron.DisplayName} nicht erreichbar: {perronError}");
                await error.WriteLineAsync("Ohne beide Server ist kein Briefing möglich.");
                activity?.SetStatus(ActivityStatusCode.Error);
                return ExitCodes.Error;
            }

            if (parlament is null)
            {
                await error.WriteLineAsync($"{settings.Parlament.DisplayName} nicht erreichbar: {parlamentError} Der Lauf geht ohne Recherche weiter (nur Anreise).");
            }

            if (perron is null)
            {
                await error.WriteLineAsync($"{settings.Perron.DisplayName} nicht erreichbar: {perronError} Der Lauf geht ohne Anreise weiter.");
            }

            await using (parlament)
            await using (perron)
            {
                await output.WriteLineAsync($"Lauf {runId}: Recherche und Reise laufen …");
                var run = new RunServices(config, new RunBudget(config.Budget), services.Backends)
                {
                    ParlamentTools = parlament?.Select(McpSettings.ParlamentTools),
                    PerronTools = perron?.Select(McpSettings.PerronTools),
                    ParlamentError = parlamentError,
                    PerronError = perronError,
                    Clock = services.Clock,
                };
                var prompt = noWait ? NoApprovalPrompt.Instance : services.Prompt(output);
                result = await new BriefingRunner(Store(config), services.Clock).StartAsync(runId, request, run, prompt, activity?.TraceId.ToString(), cancellationToken);
                SetStatus(activity, result);
            }
        }

        return await ReportAsync(result, config, output, error);
    }

    /// <summary>Continues a run waiting for approval, with a decision given in advance or interactively.</summary>
    public async Task<int> ResumeAsync(string runIdText, bool approve, string? reject, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (!RunId.TryParse(runIdText, out var runId))
        {
            await error.WriteLineAsync($"Ungültige run-id «{runIdText}» (Format yyyyMMdd-HHmmss-xxxx, siehe weibel runs).");
            return ExitCodes.Error;
        }

        if (approve && reject is not null)
        {
            await error.WriteLineAsync("Entweder --approve oder --reject, nicht beides.");
            return ExitCodes.Error;
        }

        if (reject is not null && string.IsNullOrWhiteSpace(reject))
        {
            await error.WriteLineAsync("--reject braucht einen Kommentar für den Autor.");
            return ExitCodes.Error;
        }

        if (await CliConfiguration.LoadAsync(configuration, error) is not { } config)
        {
            return ExitCodes.Error;
        }

        IApprovalPrompt prompt = approve ? new GivenApproval(ApprovalDecision.Approve())
            : reject is not null ? new GivenApproval(ApprovalDecision.Reject(reject.Trim()))
            : services.Prompt(output);

        using var telemetry = services.StartTelemetry(config.Telemetry);
        RunResult result;
        using (var activity = WeibelTelemetry.Source.StartActivity("weibel.resume"))
        {
            activity?.SetTag("weibel.run_id", runId.Value);
            var run = new RunServices(config, new RunBudget(config.Budget), services.Backends) { Clock = services.Clock };
            result = await new BriefingRunner(Store(config), services.Clock).ResumeAsync(runId, run, prompt, activity?.TraceId.ToString(), cancellationToken);
            SetStatus(activity, result);
        }

        return await ReportAsync(result, config, output, error);
    }

    /// <summary>Every run with status, newest first (AK-1.3).</summary>
    public async Task<int> ListAsync(TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (await CliConfiguration.LoadAsync(configuration, error) is not { } config)
        {
            return ExitCodes.Error;
        }

        var store = Store(config);
        var runs = await store.ListAsync(cancellationToken);
        if (runs.Count == 0)
        {
            await output.WriteLineAsync($"Keine Läufe in {store.RunsDirectory}.");
            return ExitCodes.Ok;
        }

        await output.WriteLineAsync(Row("run-id", "Status", "Termin", "Kosten USD", "Geändert", "Thema"));
        foreach (var run in runs)
        {
            await output.WriteLineAsync(Row(
                run.RunId,
                RunStatusText.German(run.Status),
                SwissTime.Format(run.Appointment),
                Cost(run.Usage),
                SwissTime.Format(run.UpdatedAt),
                run.Subject));
        }

        return ExitCodes.Ok;
    }

    private static string Row(string runId, string status, string appointment, string cost, string updated, string subject) =>
        $"{runId,-21}{status,-22}{appointment,-18}{cost,-12}{updated,-18}{subject}".TrimEnd();

    private static string Cost(BudgetUsage usage) =>
        string.Create(CultureInfo.InvariantCulture, $"{(usage.CostEstimated ? "≈ " : "")}{usage.CostUsd:0.0000}");

    private static RunStore Store(WeibelConfiguration config) => new(config.Data.DataDirectory);

    /// <summary>The server's tools, or the reason it could not be connected.</summary>
    private async Task<(McpToolSource? Source, string? Error)> TryConnectAsync(McpSettings settings, McpServerDefinition server, CancellationToken cancellationToken)
    {
        try
        {
            return (await McpToolSource.ConnectAsync(server, settings.Timeout, settings.RecordDirectory, services.McpHttp(server), cancellationToken), null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            var message = exception.Message.TrimEnd();
            return (null, message.EndsWith('.') ? message : message + ".");
        }
    }

    private static void SetStatus(Activity? activity, RunResult result)
    {
        activity?.SetTag("weibel.run.status", result.Status.ToString());
        activity?.SetStatus(result.Status is RunStatus.Failed or RunStatus.BudgetExceeded ? ActivityStatusCode.Error : ActivityStatusCode.Ok, result.Message);
    }

    private static async Task<int> ReportAsync(RunResult result, WeibelConfiguration config, TextWriter output, TextWriter error)
    {
        var id = result.RunId.Value;
        switch (result.Status)
        {
            case RunStatus.Approved:
                await output.WriteLineAsync($"Lauf {id}: freigegeben. Ausgabe:");
                foreach (var path in result.Outputs ?? [])
                {
                    await output.WriteLineAsync($"  {path}");
                }

                break;
            case RunStatus.Rejected:
                await output.WriteLineAsync(result.Message is null
                    ? $"Lauf {id}: abgelehnt nach {config.Workflow.MaxRejections} Ablehnungen, keine Ausgabe."
                    : $"Lauf {id}: abgelehnt, keine Ausgabe. {result.Message}");
                break;
            case RunStatus.AwaitingApproval:
                await output.WriteLineAsync($"Lauf {id} wartet auf Freigabe. Fortsetzen mit: weibel resume {id}");
                break;
            case RunStatus.BudgetExceeded:
                await error.WriteLineAsync($"Lauf {id} abgebrochen: {result.Message} Der Checkpoint bleibt zur Analyse erhalten.");
                break;
            default:
                await error.WriteLineAsync($"Lauf {id}: Fehler: {result.Message}");
                break;
        }

        return result.ExitCode;
    }
}
