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

    /// <summary>
    /// Why a briefing ended without a result, in the words of its page (spec 003, AK-5.2); null for the others.
    /// </summary>
    public string? Note => Interrupted ? RunPageText.InterruptedTitle : Record.Status switch
    {
        RunStatus.Rejected => RunPageText.RejectedTitle(Record.Rejections),
        RunStatus.Failed or RunStatus.BudgetExceeded or RunStatus.Cancelled => RunPageText.EndTitle(Record.Status, Record.Message),
        _ => null,
    };

    public static string FormatCost(decimal costUsd, bool estimated) =>
        costUsd.ToString("0.00", CultureInfo.InvariantCulture) + " USD" + (estimated ? " (geschätzt)" : "");

    /// <summary>«heute 10:15», «gestern 21:02», otherwise date and time; in Swiss time.</summary>
    public static string When(DateTimeOffset value, TimeProvider clock)
    {
        var day = DateOnly.FromDateTime(SwissTime.ToSwiss(value).DateTime);
        var today = DateOnly.FromDateTime(SwissTime.Now(clock).DateTime);
        var time = SwissTime.ToSwiss(value).ToString("HH:mm", CultureInfo.InvariantCulture);
        return day == today ? $"heute {time}" : day == today.AddDays(-1) ? $"gestern {time}" : SwissTime.Format(value);
    }
}

/// <summary>A filter of the list by status (AK-4.1); <see cref="Slug"/> is its value in the address (<c>/runs?status=…</c>).</summary>
/// <param name="Shown">One of the filters the page offers (spec 003, design B); the others still work in the address,
/// so links from spec 002 stay valid.</param>
public sealed record RunFilter(string Slug, string Label, Func<RunListItem, bool> Matches, bool Shown = false)
{
    public static IReadOnlyList<RunFilter> All { get; } =
    [
        new("wartet", "wartet auf dich", item => item.Waiting, Shown: true),
        new("laeuft", "in Arbeit", item => item.Record.Status == RunStatus.Running && !item.Interrupted, Shown: true),
        new("freigegeben", "freigegeben", item => item.Record.Status == RunStatus.Approved, Shown: true),
        new("nicht-abgeschlossen", "nicht abgeschlossen", item => item.Interrupted || item.Record.Status is RunStatus.Rejected or RunStatus.Cancelled or RunStatus.BudgetExceeded or RunStatus.Failed, Shown: true),
        new("abgelehnt", "abgelehnt", item => item.Record.Status == RunStatus.Rejected),
        new("abgebrochen", "abgebrochen", item => item.Record.Status is RunStatus.Cancelled or RunStatus.BudgetExceeded),
        new("fehler", "Fehler", item => item.Record.Status == RunStatus.Failed),
        new("unterbrochen", "unterbrochen", item => item.Interrupted),
    ];

    /// <summary>The label at the start of a sentence, as on the filter of the page.</summary>
    public string Title => char.ToUpperInvariant(Label[0]) + Label[1..];

    /// <summary>The filter for a value of the address; null (all runs) for none or an unknown one.</summary>
    public static RunFilter? Find(string? slug) => All.FirstOrDefault(filter => filter.Slug == slug);
}

/// <summary>
/// The runs of the data folder for the pages (AK-4.1): CLI and web UI alike, newest first. Components read runs only
/// through this, <see cref="RunStore"/> and <see cref="RunCoordinator"/> (plan.md, section 9).
/// </summary>
public sealed class RunOverview(RunStore store, RunCoordinator coordinator)
{
    /// <summary>The briefings of the scope, newest first (spec 004, AK-6.2, AK-6.3).</summary>
    public async Task<IReadOnlyList<RunListItem>> ListAsync(RunScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var records = await store.ListAsync(cancellationToken);
        var items = new List<RunListItem>(records.Count);
        foreach (var record in records.Where(record => scope.Allows(record.Owner)))
        {
            items.Add(await ItemAsync(record, cancellationToken));
        }

        return items;
    }

    /// <summary>The run with its <c>run.json</c>, or null when there is none or it is not in the scope.</summary>
    public async Task<RunListItem?> LoadAsync(RunId runId, RunScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(scope);
        return await store.LoadAsync(runId, cancellationToken) is { } record && scope.Allows(record.Owner) ? await ItemAsync(record, cancellationToken) : null;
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
