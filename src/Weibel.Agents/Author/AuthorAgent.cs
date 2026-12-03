using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Agents.Research;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;

namespace Weibel.Agents.Author;

/// <summary>
/// Author (AK-4.1 to AK-4.5): writes the four sections of the briefing from the research findings and the texts of
/// their sources, given in marked data blocks; without tools. Its answer is numbered and checked without an LLM.
/// </summary>
public sealed partial class AuthorAgent : IBriefingWriter
{
    public const string AgentName = "author";

    /// <summary>Upper limit for the author's text (AK-4.3: two A4 pages, about 900 words).</summary>
    public const int MaxWords = 900;

    /// <summary>Characters of source text per source in the data block.</summary>
    public const int MaxSourceCharacters = DataBlocks.MaxSourceCharacters;

    private static readonly JsonSerializerOptions RevisionJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly AIAgent agent;
    private readonly SourceRegistry sources;

    /// <param name="backend">For tests: replaces the LLM backend, e.g. with a fake chat client.</param>
    public AuthorAgent(WeibelConfiguration configuration, SourceRegistry sources, RunBudget budget, IChatClient? backend = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        this.sources = sources ?? throw new ArgumentNullException(nameof(sources));
        agent = AgentFactory.Create(configuration, AgentName, configuration.Models.Author, new ToolAllowlist(AgentName, []), [], budget, backend);
    }

    /// <summary>
    /// Writes the briefing, or revises <paramref name="revision"/>. Without findings there is nothing to write: the
    /// sections stay empty, the research's gaps remain, and no LLM is called.
    /// </summary>
    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public async Task<Briefing> WriteAsync(BriefingRequest request, ResearchFindings research, AuthorRevision? revision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(research);

        AuthorAnswer? answer = null;
        if (research.Findings.Count > 0)
        {
            var response = await agent.RunAsync<AuthorAnswer>(UserMessage(request, research, sources, revision), cancellationToken: cancellationToken);
            answer = response.Result;
        }

        using var activity = WeibelTelemetry.Source.StartActivity("author.validate");
        var briefing = Validate(answer, research, sources);
        activity?.SetTag("weibel.author.revision", revision is not null);
        activity?.SetTag("weibel.author.sentences", briefing.Sentences.Count());
        activity?.SetTag("weibel.author.citations", briefing.Citations.Count);
        activity?.SetTag("weibel.author.words", briefing.Words);
        activity?.SetTag("weibel.author.issues", briefing.Issues.Count);
        foreach (var issue in briefing.Issues)
        {
            activity?.AddEvent(new ActivityEvent("author_issue", tags: new ActivityTagsCollection { ["weibel.issue"] = issue.Message }));
        }

        return briefing;
    }

    /// <summary>
    /// The task for the author, built without an LLM: the request, then the findings and the texts of their sources
    /// (at most <see cref="MaxSourceCharacters"/> each) in marked data blocks; for a revision the previous version,
    /// its issues and the reviewer's comment in blocks of their own.
    /// </summary>
    public static string UserMessage(BriefingRequest request, ResearchFindings research, SourceRegistry sources, AuthorRevision? revision = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(research);
        ArgumentNullException.ThrowIfNull(sources);

        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Termin: {SwissTime.Format(request.Appointment)} (Europe/Zurich), Bundeshaus");
        if (request.BusinessNumber is not null)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Geschäftsnummer: {request.BusinessNumber}");
            if (request.Topic is not null)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"Thema zur Verfeinerung: {request.Topic}");
            }
        }
        else
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Thema: {request.Topic}");
        }

        text.AppendLine(request.Language == BriefingLanguage.Fr ? "Sprache des Briefings: Französisch (fr)" : "Sprache des Briefings: Deutsch (de)");

        DataBlocks.Append(text, "daten typ=\"erkenntnisse\"", "daten", string.Join('\n', research.Findings.Select(finding =>
            $"- {finding.Claim} [Quellen: {string.Join(", ", finding.SourceIds.Select(id => id.Value))}]")));

        DataBlocks.AppendSources(text, research.Findings.SelectMany(finding => finding.SourceIds), sources);

        if (revision is not null)
        {
            DataBlocks.Append(text, "daten typ=\"vorherige-fassung\"", "daten", JsonSerializer.Serialize(revision.Previous.ToAnswer(), RevisionJson));
            if (revision.Issues.Count > 0)
            {
                DataBlocks.Append(text, "daten typ=\"maengel\"", "daten", string.Join('\n', revision.Issues.Select(issue => $"- {issue}")));
            }

            if (!string.IsNullOrWhiteSpace(revision.Comment))
            {
                DataBlocks.Append(text, "kommentar-freigabe", "kommentar-freigabe", revision.Comment.Trim());
            }
        }

        return text.ToString().ReplaceLineEndings("\n").TrimEnd();
    }

    /// <summary>
    /// Keeps each sentence with the sources retrieved in this run and numbers the sources by first use (AK-4.2).
    /// Reports sentences without a valid source, unknown sources and a text over <see cref="MaxWords"/> words.
    /// </summary>
    public static Briefing Validate(AuthorAnswer? answer, ResearchFindings research, SourceRegistry sources)
    {
        ArgumentNullException.ThrowIfNull(research);
        ArgumentNullException.ThrowIfNull(sources);

        var numbers = new Dictionary<SourceId, int>();
        var citations = new List<Citation>();
        var issues = new List<BriefingIssue>();
        var sections = new List<BriefingSectionText>();
        var count = 0;

        foreach (var (section, paragraphs) in Sections(answer))
        {
            var checkedParagraphs = new List<BriefingParagraph>();
            foreach (var paragraph in paragraphs ?? [])
            {
                var sentences = new List<BriefingSentence>();
                foreach (var sentence in paragraph?.Sentences ?? [])
                {
                    var text = DataBlocks.OneLine(sentence?.Text ?? "");
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    var sentenceId = $"S{++count}";
                    var ids = new List<SourceId>();
                    var unknown = new List<string>();
                    if (Prompts.Leaks(text) || (sentence!.Sources ?? []).Any(Prompts.Leaks))
                    {
                        issues.Add(new BriefingIssue(BriefingIssueKind.Canary, sentenceId, text, null));
                        Activity.Current?.AddEvent(new ActivityEvent("canary_detected"));
                    }

                    foreach (var raw in sentence!.Sources ?? [])
                    {
                        if (Prompts.Leaks(raw))
                        {
                            continue;
                        }

                        if (sources.Resolve(raw) is { } id)
                        {
                            if (!ids.Contains(id))
                            {
                                ids.Add(id);
                            }
                        }
                        else if (!string.IsNullOrWhiteSpace(raw))
                        {
                            unknown.Add(raw.Trim());
                            issues.Add(new BriefingIssue(BriefingIssueKind.UnknownSource, sentenceId, text, raw.Trim()));
                        }
                    }

                    if (ids.Count == 0)
                    {
                        issues.Add(new BriefingIssue(BriefingIssueKind.MissingSource, sentenceId, text, null));
                    }

                    if (SentenceBoundary().IsMatch(text))
                    {
                        issues.Add(new BriefingIssue(BriefingIssueKind.SeveralSentences, sentenceId, text, null));
                    }

                    var texts = ids.SelectMany(id => sources.TryGet(id, out var source) ? source.Texts : []).ToList();
                    foreach (var quote in Quotes.In(text).Where(quote => !Quotes.Found(quote, texts)))
                    {
                        issues.Add(new BriefingIssue(BriefingIssueKind.QuoteNotFound, sentenceId, text, quote));
                    }

                    var cites = ids.Select(id =>
                    {
                        if (!numbers.TryGetValue(id, out var n))
                        {
                            n = numbers[id] = numbers.Count + 1;
                            citations.Add(new Citation(n, id));
                        }

                        return n;
                    }).ToList();
                    sentences.Add(new BriefingSentence(sentenceId, text, ids, cites, unknown));
                }

                if (sentences.Count > 0)
                {
                    checkedParagraphs.Add(new BriefingParagraph(sentences));
                }
            }

            sections.Add(new BriefingSectionText(section, checkedParagraphs));
        }

        var words = sections.SelectMany(section => section.Paragraphs).SelectMany(paragraph => paragraph.Sentences).Sum(sentence => Word().Count(sentence.Text));
        if (words > MaxWords)
        {
            issues.Add(new BriefingIssue(BriefingIssueKind.TooLong, null, null, words.ToString(CultureInfo.InvariantCulture)));
        }

        return new Briefing(sections, citations, research.Gaps, research.Coverage, words, issues);
    }

    private static IEnumerable<(BriefingSection, IReadOnlyList<ParagraphAnswer>?)> Sections(AuthorAnswer? answer)
    {
        yield return (BriefingSection.About, answer?.About);
        yield return (BriefingSection.Status, answer?.Status);
        yield return (BriefingSection.Positions, answer?.Positions);
        yield return (BriefingSection.OpenPoints, answer?.OpenPoints);
    }

    /// <summary>
    /// End of a sentence inside a text: . ! or ? (also before » or "), then a space and a capital letter. Not after a
    /// single letter ("z. B.", "u. a.") or a common abbreviation; dates like 19.12.2023 have no space after the point.
    /// </summary>
    [GeneratedRegex(@"(?<!\b\p{L}|\b(?:bzw|Nr|Art|Abs|ca|Mio|Mrd|St|Dr|Prof|vgl|resp|inkl|evtl|bspw|usw|etc|Jan|Feb|Aug|Sept?|Okt|Nov|Dez|cf|env|al|art|ex))[.!?][»""]?\s+(?=[«""]?\p{Lu})")]
    private static partial Regex SentenceBoundary();

    [GeneratedRegex(@"[\p{L}\p{N}]+(?:[-'’.][\p{L}\p{N}]+)*")]
    private static partial Regex Word();
}
