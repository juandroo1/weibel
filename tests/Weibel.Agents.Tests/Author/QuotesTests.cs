using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Core.Sources;

namespace Weibel.Agents.Tests.Author;

/// <summary>Literal quotes must occur in a source of their sentence (AK-5.1).</summary>
public class QuotesTests
{
    private static readonly SourceId Roth = new("transcript:1", "de");
    private static readonly SourceId Wicki = new("transcript:2", "de");

    private static SourceRegistry Sources()
    {
        var sources = new SourceRegistry();
        sources.Add(new RetrievedSource(Roth, "transcript", null, "Roth David", "S", "NR", null, [], null, ["Die Schweiz ist ein stolzes\nEisenbahn­land – und bleibt es."]));
        sources.Add(new RetrievedSource(Wicki, "transcript", null, "Wicki Hans", "RL", "SR", null, [], null, ["Unterhalt vor Ausbau, sagte die Kommission."]));
        return sources;
    }

    private static Briefing Validate(string text, params string[] ids) => AuthorAgent.Validate(
        new AuthorAnswer([new ParagraphAnswer([new SentenceAnswer(text, ids)])], [], [], []),
        new ResearchFindings([], [], null, [], [], []),
        Sources());

    [Fact]
    public void Finds_every_quote_of_a_sentence()
    {
        Assert.Equal(["ein stolzes Eisenbahnland", "Unterhalt vor Ausbau"], Quotes.In("Er sprach von «ein stolzes Eisenbahnland» und «Unterhalt vor Ausbau»."));
        Assert.Empty(Quotes.In("Kein Zitat, nur „andere“ Zeichen und «»."));
    }

    [Theory]
    [InlineData("ein stolzes Eisenbahnland")]
    [InlineData("Ein  stolzes eisenbahnland")]
    [InlineData("Eisenbahnland - und bleibt es")]
    [InlineData("Eisenbahnland — und bleibt es.")]
    public void Normalises_case_space_dashes_and_soft_hyphens(string quote)
    {
        Assert.True(Quotes.Found(quote, ["Die Schweiz ist ein stolzes\nEisenbahn­land – und bleibt es."]));
    }

    [Fact]
    public void A_quote_from_another_source_than_the_sentence_cites_is_reported()
    {
        var wrong = Validate("Die Kommission sagte «Unterhalt vor Ausbau».", "transcript:1@de");
        var right = Validate("Die Kommission sagte «Unterhalt vor Ausbau».", "transcript:1@de", "transcript:2@de");
        var invented = Validate("Roth sagte «ein stolzes Land» und «ein stolzes Eisenbahnland».", "transcript:1@de");

        var issue = Assert.Single(wrong.Issues);
        Assert.Equal((BriefingIssueKind.QuoteNotFound, "S1", "Unterhalt vor Ausbau"), (issue.Kind, issue.SentenceId, issue.Detail));
        Assert.Equal("Das wörtliche Zitat «Unterhalt vor Ausbau» steht in keiner Quelle des Satzes «Die Kommission sagte «Unterhalt vor Ausbau».».", issue.Message);
        Assert.True(issue.RemovesSentence);
        Assert.Empty(right.Issues);
        Assert.Equal(["ein stolzes Land"], invented.Issues.Select(issue => issue.Detail));
    }
}
