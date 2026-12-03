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
/// <param name="UnknownSources">Ids the author gave that were not retrieved in this run.</param>
public sealed record BriefingSentence(string Text, IReadOnlyList<SourceId> SourceIds, IReadOnlyList<int> Citations, IReadOnlyList<string> UnknownSources);

public sealed record BriefingParagraph(IReadOnlyList<BriefingSentence> Sentences);

public sealed record BriefingSectionText(BriefingSection Section, IReadOnlyList<BriefingParagraph> Paragraphs);

/// <summary>A number in the source list (plan.md, section 4: <c>citations: [{ n, source_id }]</c>), assigned by Weibel.</summary>
public sealed record Citation(int N, SourceId SourceId);

/// <summary>
/// Checked result of the author (plan.md, section 4: <c>Briefing</c>). <see cref="Issues"/> lists sentences without a
/// valid source, unknown sources and a text over <see cref="AuthorAgent.MaxWords"/> words; nothing is corrected.
/// </summary>
public sealed record Briefing(
    IReadOnlyList<BriefingSectionText> Sections,
    IReadOnlyList<Citation> Citations,
    IReadOnlyList<string> Gaps,
    Coverage? Coverage,
    int Words,
    IReadOnlyList<string> Issues)
{
    public IReadOnlyList<BriefingParagraph> Paragraphs(BriefingSection section) =>
        Sections.FirstOrDefault(text => text.Section == section)?.Paragraphs ?? [];

    public IEnumerable<BriefingSentence> Sentences => Sections.SelectMany(section => section.Paragraphs).SelectMany(paragraph => paragraph.Sentences);

    /// <summary>The briefing in the author's own format, for a revision (AK-5.3, AK-6.2).</summary>
    public AuthorAnswer ToAnswer()
    {
        IReadOnlyList<ParagraphAnswer> Of(BriefingSection section) => [.. Paragraphs(section).Select(paragraph => new ParagraphAnswer(
            [.. paragraph.Sentences.Select(sentence => new SentenceAnswer(sentence.Text, [.. sentence.SourceIds.Select(id => id.Value), .. sentence.UnknownSources]))]))];
        return new AuthorAnswer(Of(BriefingSection.About), Of(BriefingSection.Status), Of(BriefingSection.Positions), Of(BriefingSection.OpenPoints));
    }
}

/// <summary>What goes back to the author: the previous version with the fact check's issues and/or a reviewer's comment.</summary>
public sealed record AuthorRevision(Briefing Previous, IReadOnlyList<string> Issues, string? Comment);
