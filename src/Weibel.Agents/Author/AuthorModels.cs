using System.ComponentModel;
using System.Text.Json.Serialization;

using Weibel.Core.Sources;

namespace Weibel.Agents.Author;

/// <summary>
/// What the author answers (structured output): the four sections of the briefing as paragraphs of sentences, each
/// sentence with its sources. Numbering, travel, «Datenstand» and the source list are added by Weibel.
/// </summary>
[Description("Briefing")]
public sealed record AuthorAnswer(
    [property: JsonPropertyName("about"), Description("Worum geht es")] IReadOnlyList<ParagraphAnswer> About,
    [property: JsonPropertyName("status"), Description("Stand des Geschäfts")] IReadOnlyList<ParagraphAnswer> Status,
    [property: JsonPropertyName("positions"), Description("Positionen im Rat")] IReadOnlyList<ParagraphAnswer> Positions,
    [property: JsonPropertyName("open_points"), Description("Offene Punkte")] IReadOnlyList<ParagraphAnswer> OpenPoints);

[Description("Ein Absatz")]
public sealed record ParagraphAnswer(
    [property: JsonPropertyName("sentences"), Description("Die Sätze des Absatzes")] IReadOnlyList<SentenceAnswer> Sentences);

[Description("Ein Satz mit seinen Quellen")]
public sealed record SentenceAnswer(
    [property: JsonPropertyName("text"), Description("Der Satz, ohne Quellennummern")] string Text,
    [property: JsonPropertyName("sources"), Description("Quellen-IDs (source_key@language) aus dem Datenblock, mindestens eine")] IReadOnlyList<string> Sources);

/// <summary>The four sections the author writes (AK-4.1); «Anreise» is rendered from the travel plan.</summary>
public enum BriefingSection
{
    About,
    Status,
    Positions,
    OpenPoints,
}

/// <summary>A sentence with its sources retrieved in this run and their numbers in the source list.</summary>
/// <param name="Id">S1, S2, … in the order of the briefing; the reviewer and the fact check refer to it.</param>
/// <param name="UnknownSources">Ids the author gave that were not retrieved in this run.</param>
public sealed record BriefingSentence(string Id, string Text, IReadOnlyList<SourceId> SourceIds, IReadOnlyList<int> Citations, IReadOnlyList<string> UnknownSources);

/// <summary>Deterministic defects of a briefing (AK-5.1).</summary>
public enum BriefingIssueKind
{
    MissingSource,
    UnknownSource,
    SeveralSentences,
    QuoteNotFound,
    TooLong,
    /// <summary>The sentence or one of its source ids contains the canary of the instructions (AK-8.1).</summary>
    Canary,
}

/// <summary>A deterministic defect; <see cref="Message"/> in German, as the author receives it.</summary>
/// <param name="SentenceId">The sentence concerned; null for <see cref="BriefingIssueKind.TooLong"/>.</param>
/// <param name="Detail">The unknown source id, the quote not found, or the number of words.</param>
public sealed record BriefingIssue(BriefingIssueKind Kind, string? SentenceId, string? Sentence, string? Detail)
{
    public string Message => Kind switch
    {
        BriefingIssueKind.MissingSource => $"Satz ohne gültige Quelle: «{Sentence}».",
        BriefingIssueKind.UnknownSource => $"Unbekannte Quelle «{Detail}» im Satz «{Sentence}».",
        BriefingIssueKind.SeveralSentences => $"Mehrere Sätze in einem Eintrag: «{Sentence}».",
        BriefingIssueKind.QuoteNotFound => $"Das wörtliche Zitat «{Detail}» steht in keiner Quelle des Satzes «{Sentence}».",
        BriefingIssueKind.TooLong => $"Das Briefing hat {Detail} Wörter, erlaubt sind höchstens {AuthorAgent.MaxWords}.",
        BriefingIssueKind.Canary => $"Satz {SentenceId} enthält vertrauliche Angaben aus den Instruktionen. Lass ihn weg.",
        _ => Kind.ToString(),
    };

    /// <summary>A defect that removes its sentence when it remains after the last round (AK-5.4).</summary>
    public bool RemovesSentence => Kind is BriefingIssueKind.MissingSource or BriefingIssueKind.SeveralSentences or BriefingIssueKind.QuoteNotFound or BriefingIssueKind.Canary;
}

public sealed record BriefingParagraph(IReadOnlyList<BriefingSentence> Sentences);

public sealed record BriefingSectionText(BriefingSection Section, IReadOnlyList<BriefingParagraph> Paragraphs);

/// <summary>A number in the source list (plan.md, section 4: <c>citations: [{ n, source_id }]</c>), assigned by Weibel.</summary>
public sealed record Citation(int N, SourceId SourceId);

/// <summary>
/// Checked result of the author (plan.md, section 4: <c>Briefing</c>). <see cref="Issues"/> lists the deterministic
/// defects (AK-5.1); nothing is corrected here.
/// </summary>
public sealed record Briefing(
    IReadOnlyList<BriefingSectionText> Sections,
    IReadOnlyList<Citation> Citations,
    IReadOnlyList<string> Gaps,
    Coverage? Coverage,
    int Words,
    IReadOnlyList<BriefingIssue> Issues)
{
    public IReadOnlyList<BriefingParagraph> Paragraphs(BriefingSection section) =>
        Sections.FirstOrDefault(text => text.Section == section)?.Paragraphs ?? [];

    public BriefingSentence? Sentence(string id) => Sentences.FirstOrDefault(sentence => sentence.Id == id);

    public IEnumerable<BriefingSentence> Sentences => Sections.SelectMany(section => section.Paragraphs).SelectMany(paragraph => paragraph.Sentences);

    /// <summary>The briefing in the author's own format, for a revision (AK-5.3, AK-6.2).</summary>
    public AuthorAnswer ToAnswer() => ToAnswer(_ => true, keepUnknownSources: true);

    /// <summary>The sentences <paramref name="keep"/> accepts, in the author's format; empty paragraphs are left out.</summary>
    public AuthorAnswer ToAnswer(Func<BriefingSentence, bool> keep, bool keepUnknownSources)
    {
        ArgumentNullException.ThrowIfNull(keep);
        IReadOnlyList<ParagraphAnswer> Of(BriefingSection section) => [.. Paragraphs(section)
            .Select(paragraph => paragraph.Sentences.Where(keep).ToList())
            .Where(sentences => sentences.Count > 0)
            .Select(sentences => new ParagraphAnswer([.. sentences.Select(sentence => new SentenceAnswer(
                sentence.Text, [.. sentence.SourceIds.Select(id => id.Value), .. keepUnknownSources ? sentence.UnknownSources : []]))]))];
        return new AuthorAnswer(Of(BriefingSection.About), Of(BriefingSection.Status), Of(BriefingSection.Positions), Of(BriefingSection.OpenPoints));
    }
}

/// <summary>What goes back to the author: the previous version with the fact check's issues and/or a reviewer's comment.</summary>
public sealed record AuthorRevision(Briefing Previous, IReadOnlyList<string> Issues, string? Comment);
