using System.Globalization;

using Microsoft.Extensions.Configuration;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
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

        var launcher = Launcher(config);
        var intake = launcher.Validate(input);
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
        RunResult result;
        await using (var prepared = await launcher.PrepareAsync(request, "weibel.brief", cancellationToken))
        {
            // AK-8.3: one server missing is a partial result with a note; without both there is nothing to brief.
            if (!prepared.CanRun)
            {
                foreach (var outage in prepared.Outages)
                {
                    await error.WriteLineAsync($"{outage.Server.DisplayName} nicht erreichbar: {outage.Reason}");
                }

                await error.WriteLineAsync("Ohne beide Server ist kein Briefing möglich.");
                return ExitCodes.Error;
            }

            foreach (var outage in prepared.Outages)
            {
                var consequence = outage.Server == config.McpSettings.Parlament
                    ? "Der Lauf geht ohne Recherche weiter (nur Anreise)."
                    : "Der Lauf geht ohne Anreise weiter.";
                await error.WriteLineAsync($"{outage.Server.DisplayName} nicht erreichbar: {outage.Reason} {consequence}");
            }

            await output.WriteLineAsync($"Lauf {prepared.RunId}: Recherche und Reise laufen …");
            var prompt = noWait ? NoApprovalPrompt.Instance : services.Prompt(output);
            result = await prepared.RunAsync(prompt, cancellationToken);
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
        var result = await Launcher(config).ResumeAsync(runId, prompt, "weibel.resume", cancellationToken);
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

        var store = Launcher(config).Store;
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

    private RunLauncher Launcher(WeibelConfiguration config) => new(config, services.Clock, services.Backends, services.McpHttp);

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
            case RunStatus.Cancelled:
                await error.WriteLineAsync($"Lauf {id} abgebrochen. Der Checkpoint bleibt zur Analyse erhalten.");
                break;
            default:
                await error.WriteLineAsync($"Lauf {id}: Fehler: {result.Message}");
                break;
        }

        return result.ExitCode;
    }
}
