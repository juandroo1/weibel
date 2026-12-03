using Weibel.Core.Configuration;
using Weibel.Core.Telemetry;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Output;

/// <summary>
/// Writes the output of an approved run into its directory (AK-7.1): <c>briefing.md</c>, <c>anreise.ics</c> and
/// <c>run-report.json</c>. The only place that writes them, called only after an approval (AK-7.2).
/// </summary>
public static class RunOutput
{
    public const string BriefingFile = "briefing.md";
    public const string CalendarFile = "anreise.ics";
    public const string ReportFile = "run-report.json";

    /// <returns>The full paths of the files written.</returns>
    public static async Task<IReadOnlyList<string>> WriteAsync(string directory, RunRecord record, RunOutcome outcome, WeibelConfiguration configuration, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Status != RunStatus.Approved || outcome.Markdown is null)
        {
            throw new InvalidOperationException($"Ausgabe nur nach Freigabe, nicht bei Status {outcome.Status}.");
        }

        using var activity = WeibelTelemetry.Source.StartActivity("output.write");
        activity?.SetTag("weibel.run_id", record.RunId);
        var state = outcome.State;
        var approvedAt = state.Approvals.LastOrDefault()?.At ?? record.UpdatedAt;
        var calendar = BriefingCalendar.Render(state.Request, state.Checked.Travel, record.RunId, approvedAt);
        activity?.SetTag("weibel.output.travel_event", state.Checked.Travel?.Recommended is not null);
        var report = RunReport.Create(record, state, configuration, [BriefingFile, CalendarFile, ReportFile]);

        Directory.CreateDirectory(directory);
        var files = new List<string>();
        foreach (var (name, content) in new[] { (BriefingFile, outcome.Markdown.TrimEnd() + "\n"), (CalendarFile, calendar), (ReportFile, report.ToJson()) })
        {
            var path = Path.Combine(directory, name);
            await File.WriteAllTextAsync(path, content, cancellationToken);
            files.Add(path);
        }

        return files;
    }
}
