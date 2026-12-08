using System.Globalization;
using System.Text.Json;

using Weibel.Core.Requests;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Runs;

/// <summary>
/// A run as the lists show it (spec 002, AK-4.1): its <c>run.json</c> and whether it was interrupted, that is, still
/// «läuft» although no process works on it any more (plan.md, section 3.5). <c>run.json</c> stays as it is.
/// </summary>
public sealed record RunListItem(RunRecord Record, bool Interrupted)
{
    public bool Waiting => Record.Status == RunStatus.AwaitingApproval;

    public string StatusText => Interrupted ? WebStatusText.Interrupted : WebStatusText.Of(Record.Status);

    public string CostText => FormatCost(Record.Usage.CostUsd, Record.Usage.CostEstimated);

    public string OriginText => Origin(Record.Origin);

    public static string FormatCost(decimal costUsd, bool estimated) =>
        costUsd.ToString("0.00", CultureInfo.InvariantCulture) + " USD" + (estimated ? " (geschätzt)" : "");

    public static string Origin(RunSurface surface) => surface switch
    {
        RunSurface.Web => "Browser",
        RunSurface.Eval => "Eval-Runner",
        _ => "CLI",
    };
}

/// <summary>A filter of the list by status (AK-4.1); <see cref="Slug"/> is its value in the address (<c>/runs?status=…</c>).</summary>
public sealed record RunFilter(string Slug, string Label, Func<RunListItem, bool> Matches)
{
    public static IReadOnlyList<RunFilter> All { get; } =
    [
        new("laeuft", "in Arbeit", item => item.Record.Status == RunStatus.Running && !item.Interrupted),
        new("wartet", "wartet auf dich", item => item.Waiting),
        new("freigegeben", "freigegeben", item => item.Record.Status == RunStatus.Approved),
        new("abgelehnt", "abgelehnt", item => item.Record.Status == RunStatus.Rejected),
        new("abgebrochen", "abgebrochen", item => item.Record.Status is RunStatus.Cancelled or RunStatus.BudgetExceeded),
        new("fehler", "Fehler", item => item.Record.Status == RunStatus.Failed),
        new("unterbrochen", "unterbrochen", item => item.Interrupted),
    ];

    /// <summary>The filter for a value of the address; null (all runs) for none or an unknown one.</summary>
    public static RunFilter? Find(string? slug) => All.FirstOrDefault(filter => filter.Slug == slug);
}

/// <summary>
/// The runs of the data folder for the pages (AK-4.1): CLI and web UI alike, newest first. Components read runs only
/// through this, <see cref="RunStore"/> and <see cref="RunCoordinator"/> (plan.md, section 9).
/// </summary>
public sealed class RunOverview(RunStore store, RunCoordinator coordinator)
{
    public async Task<IReadOnlyList<RunListItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        var records = await store.ListAsync(cancellationToken);
        var items = new List<RunListItem>(records.Count);
        foreach (var record in records)
        {
            items.Add(await ItemAsync(record, cancellationToken));
        }

        return items;
    }

    /// <summary>The run with its <c>run.json</c>, or null when there is none.</summary>
    public async Task<RunListItem?> LoadAsync(RunId runId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(runId);
        return await store.LoadAsync(runId, cancellationToken) is { } record ? await ItemAsync(record, cancellationToken) : null;
    }

    /// <summary>
    /// «läuft» with a free lock and not active here: interrupted. The runner saves the end before it releases the lock,
    /// so <c>run.json</c> is read again after the lock was found free; a run that just ended is not taken for one.
    /// </summary>
    private async Task<RunListItem> ItemAsync(RunRecord record, CancellationToken cancellationToken)
    {
        if (record.Status != RunStatus.Running || !RunId.TryParse(record.RunId, out var runId) || coordinator.ActiveRuns.Contains(runId) || store.IsLocked(runId))
        {
            return new RunListItem(record, Interrupted: false);
        }

        var current = await store.LoadAsync(runId, cancellationToken) ?? record;
        return new RunListItem(current, current.Status == RunStatus.Running && !coordinator.ActiveRuns.Contains(runId));
    }

    /// <summary>For the lists: a broken or half written file of another process keeps the last list.</summary>
    public static bool IsReadError(Exception exception) => exception is IOException or JsonException or UnauthorizedAccessException;
}
