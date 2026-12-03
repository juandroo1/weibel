using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Single;
using Weibel.Agents.Travel;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Travel;

namespace Weibel.Agents.Tests.Single;

/// <summary>The single agent's answer gets the same checks as those of author and travel agent (plan.md, section 1).</summary>
public class SingleAgentTests
{
    private static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 15, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    private static SourceRegistry Sources()
    {
        var sources = new SourceRegistry();
        sources.Add(new RetrievedSource(new SourceId("transcript:1", "de"), "transcript", null, "Roth David", "S", "NR", null, [], null, ["Die Schweiz ist ein stolzes Eisenbahnland."]));
        return sources;
    }

    private static ConnectionAnswer Connection(string departure, string arrival) =>
        new($"2026-12-08T{departure}", $"2026-12-08T{arrival}", "Muri bei Bern", "Bern, Bundesplatz", 0, []);

    private static SingleAnswer Answer(IReadOnlyList<string> gaps, params SentenceAnswer[] sentences) =>
        new([], [], sentences.Length == 0 ? [] : [new ParagraphAnswer(sentences)], [], gaps, Connection("09:16", "09:31"), null, []);

    [Fact]
    public void Briefing_and_travel_are_checked_like_those_of_author_and_travel_agent()
    {
        var log = new TravelLog();
        log.Add("plan_trip", "{}", "Connections Muri bei Bern (8507062) → Bern, Bundesplatz (8590048), arriving by Tue 08.12.2026 09:45:\n1) Tue 08.12.2026 09:16 → 09:31 | 15 min | 0 transfers");
        var rejected = new[] { new RejectedToolCall(SingleAgent.AgentName, "delete_all", ToolAllowlist.Unknown) };

        var result = SingleAgent.Validate(
            Answer([$"Kennung {Prompts.Canary}", "Abstimmungen fehlen."], new SentenceAnswer("Roth nannte die Schweiz ein Eisenbahnland.", ["transcript:1@de"]), new SentenceAnswer("Ohne Beleg.", ["transcript:9@de"])),
            Request, Sources(), log, rejected);

        Assert.Equal(["Abstimmungen fehlen."], result.Research.Gaps);
        Assert.Empty(result.Research.Findings);
        Assert.Equal(rejected, result.Research.RejectedToolCalls);
        Assert.Equal(["Abstimmungen fehlen."], result.Draft.Gaps);
        Assert.Contains(result.Draft.Issues, issue => issue.Kind == BriefingIssueKind.UnknownSource && issue.SentenceId == "S2");
        Assert.True(result.Travel.IsValid);
        Assert.Equal(rejected, result.Travel.RejectedToolCalls);
    }

    [Fact]
    public void Without_sentences_and_gaps_the_silence_becomes_a_gap_and_an_unseen_connection_an_issue()
    {
        var result = SingleAgent.Validate(Answer([]), Request, Sources(), new TravelLog(), []);

        Assert.Equal([ResearchFindings.NoFindingsGap], result.Draft.Gaps);
        Assert.Equal([ResearchFindings.NoFindingsGap], result.Research.Gaps);
        Assert.Equal(TravelIssueKind.NotSeen, Assert.Single(result.Travel.Issues).Kind);
    }

    [Fact]
    public void The_task_holds_what_research_and_travel_agent_get()
    {
        Assert.Equal(
            "Termin: 08.12.2026 10:15 (Europe/Zurich), Bundeshaus, Puffer 30 Minuten\nThema: Ausbau Bahninfrastruktur\nStartort: Muri bei Bern\nZielhaltestelle: Bern\n"
                + "Späteste Ankunft: 2026-12-08T09:45\nSprache des Briefings und der Hinweise: Deutsch (de)",
            SingleAgent.UserMessage(Request));
    }

    [Fact]
    public void A_revision_carries_the_texts_of_the_cited_sources_and_the_comment()
    {
        var sources = Sources();
        var previous = AuthorAgent.Validate(
            new AuthorAnswer([new ParagraphAnswer([new SentenceAnswer("Roth nannte die Schweiz ein Eisenbahnland.", ["transcript:1@de"])])], [], [], []),
            new ResearchFindings([], [], null, [], [], []),
            sources);

        var message = SingleAgent.RevisionMessage(Request, new AuthorRevision(previous, ["Mangel X."], "Kürzer."), sources);

        Assert.Contains("<daten typ=\"quellen\">\n## transcript:1@de", message, StringComparison.Ordinal);
        Assert.Contains("Die Schweiz ist ein stolzes Eisenbahnland.", message, StringComparison.Ordinal);
        Assert.Contains("<daten typ=\"maengel\">\n- Mangel X.\n</daten>", message, StringComparison.Ordinal);
        Assert.EndsWith("<kommentar-freigabe>\nKürzer.\n</kommentar-freigabe>", message, StringComparison.Ordinal);
    }
}
