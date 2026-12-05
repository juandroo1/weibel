using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Weibel.Core.Sources;

/// <summary>
/// Identifies a source of Parlament-RAG: <c>source_key@language</c>, e.g. <c>transcript:333119@de</c>
/// (plan.md, section 3: <c>source_key</c> is unique only together with the language).
/// </summary>
public sealed record SourceId(string SourceKey, string Language)
{
    public string Value => $"{SourceKey}@{Language}";

    public override string ToString() => Value;

    public static bool TryParse([NotNullWhen(true)] string? value, [NotNullWhen(true)] out SourceId? id)
    {
        id = null;
        var text = value?.Trim();
        var at = text?.LastIndexOf('@') ?? -1;
        if (text is null || at <= 0 || at == text.Length - 1)
        {
            return false;
        }

        id = new SourceId(text[..at], text[(at + 1)..]);
        return true;
    }
}

/// <summary>Period covered by the corpus of Parlament-RAG (the «Datenstand», AK-4.5).</summary>
public sealed record Coverage(
    [property: JsonPropertyName("first")] DateOnly? First,
    [property: JsonPropertyName("last")] DateOnly? Last,
    [property: JsonPropertyName("partial")] bool Partial);

/// <summary>A source whose text was read in this run, with what the briefing needs to cite it.</summary>
public sealed record RetrievedSource(
    SourceId Id,
    string SourceType,
    string? Title,
    string? SpeakerName,
    string? ParlGroup,
    string? Council,
    DateOnly? Date,
    IReadOnlyList<string> BusinessNumbers,
    string? Url,
    IReadOnlyList<string> Texts,
    string? SpeakerFunction = null);

/// <summary>The sources of a run and their coverage, for a checkpoint (AK-6.3).</summary>
public sealed record SourceSnapshot(IReadOnlyList<RetrievedSource> Sources, Coverage? Coverage);

/// <summary>
/// The sources retrieved in one run (AK-2.2), filled from the results of the Parlament tools. A source counts only
/// once its text was in a tool result: hits of search_debates (a section), get_document (the whole text) and the
/// business text of get_business; speeches that get_business only lists do not count until read with get_document.
/// Thread-safe: research and the other branches of a run share it.
/// </summary>
public sealed class SourceRegistry
{
    private readonly ConcurrentDictionary<SourceId, RetrievedSource> sources = new();
    private readonly Lock coverageGate = new();
    private Coverage? coverage;

    public IReadOnlyCollection<RetrievedSource> All => [.. sources.Values.OrderBy(source => source.Id.Value, StringComparer.Ordinal)];

    /// <summary>Union of the coverage reported by the tools; null when no tool reported one.</summary>
    public Coverage? Coverage
    {
        get
        {
            lock (coverageGate)
            {
                return coverage;
            }
        }
    }

    public bool TryGet(SourceId id, [NotNullWhen(true)] out RetrievedSource? source) => sources.TryGetValue(id, out source);

    /// <summary>The ids of a source key in every language read.</summary>
    public IReadOnlyList<SourceId> WithKey(string sourceKey) =>
        [.. sources.Keys.Where(id => id.SourceKey == sourceKey).OrderBy(id => id.Language, StringComparer.Ordinal)];

    /// <summary>
    /// The id of a source retrieved in this run: <c>key@language</c> as given, or a key without language when it was
    /// read in one language only; otherwise null.
    /// </summary>
    public SourceId? Resolve(string? raw)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (SourceId.TryParse(text, out var id))
        {
            return TryGet(id, out _) ? id : null;
        }

        return WithKey(text) is [var only] ? only : null;
    }

    /// <summary>Adds a source or, if it is already known, the text not yet recorded.</summary>
    public void Add(RetrievedSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        sources.AddOrUpdate(
            source.Id,
            source,
            (_, known) => known with { Texts = [.. known.Texts, .. source.Texts.Where(text => !known.Texts.Contains(text))] });
    }

    public void AddCoverage(Coverage reported)
    {
        ArgumentNullException.ThrowIfNull(reported);
        lock (coverageGate)
        {
            coverage = coverage is null
                ? reported
                : new Coverage(Min(coverage.First, reported.First), Max(coverage.Last, reported.Last), coverage.Partial || reported.Partial);
        }
    }

    public SourceSnapshot Snapshot() => new(All.ToList(), Coverage);

    /// <summary>Adds the sources and coverage of a checkpoint, e.g. when a run continues in a new process.</summary>
    public void Restore(SourceSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        foreach (var source in snapshot.Sources)
        {
            Add(source);
        }

        if (snapshot.Coverage is { } reported)
        {
            AddCoverage(reported);
        }
    }

    private static DateOnly? Min(DateOnly? a, DateOnly? b) => a is null ? b : b is null ? a : a < b ? a : b;

    private static DateOnly? Max(DateOnly? a, DateOnly? b) => a is null ? b : b is null ? a : a > b ? a : b;
}
