using Weibel.Core.Requests;
using Weibel.Web.Hosting;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Runs;

/// <summary>A file of an approved run that can be downloaded (spec 002, AK-4.2).</summary>
public sealed record RunFile(string Name, string Label, string ContentType);

/// <summary>
/// Downloads of a run (AK-4.4): <c>GET /runs/{run-id}/files/{name}</c>, only <c>briefing.md</c>, <c>anreise.ics</c>
/// and <c>run-report.json</c>, only after the approval (AK-7.2 of spec 001); anything else is 404.
/// </summary>
public static class RunFiles
{
    public const string Route = "/runs/{runId}/files/{name}";

    public static IReadOnlyList<RunFile> All { get; } =
    [
        new(RunOutput.BriefingFile, "Briefing", "text/markdown; charset=utf-8"),
        new(RunOutput.CalendarFile, "Kalenderdatei", "text/calendar; charset=utf-8"),
        new(RunOutput.ReportFile, "Bericht des Laufs", "application/json; charset=utf-8"),
    ];

    /// <summary>Relative to the base address of the page.</summary>
    public static string Url(RunId runId, string name) => $"runs/{runId}/files/{name}";

    /// <summary>The full path of an allowed file of an approved run, or null.</summary>
    public static Task<(RunFile File, string Path)?> FindAsync(RunStore store, string runId, string name, CancellationToken cancellationToken = default) =>
        FindAsync(store, runId, name, RunScope.Everyone, cancellationToken);

    /// <param name="scope">Only files of own briefings with accounts (spec 004, AK-6.2); a foreign one is not found.</param>
    public static async Task<(RunFile File, string Path)?> FindAsync(RunStore store, string runId, string name, RunScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(scope);
        if (!RunId.TryParse(runId, out var id) || All.FirstOrDefault(file => file.Name == name) is not { } file)
        {
            return null;
        }

        if (await store.LoadAsync(id, cancellationToken) is not { Status: RunStatus.Approved } record || !scope.Allows(record.Owner))
        {
            return null;
        }

        var path = Path.GetFullPath(Path.Combine(store.RunDirectory(id), file.Name));
        return File.Exists(path) ? (file, path) : null;
    }

    /// <summary>The files of an approved run that are there, and the names of those that are not.</summary>
    public static (IReadOnlyList<RunFile> Present, IReadOnlyList<string> Missing) Of(RunStore store, RunId runId)
    {
        ArgumentNullException.ThrowIfNull(store);
        var directory = store.RunDirectory(runId);
        var present = All.Where(file => File.Exists(Path.Combine(directory, file.Name))).ToList();
        return (present, [.. All.Except(present).Select(file => file.Name)]);
    }

    public static IEndpointConventionBuilder MapRunFiles(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Route, async (string runId, string name, RunStore store, WebSettings settings, HttpContext http, CancellationToken cancellationToken) =>
            await FindAsync(store, runId, name, RunScope.For(settings, http.User), cancellationToken) is { } found
                ? Results.File(found.Path, found.File.ContentType, found.File.Name)
                : Results.NotFound());
}
