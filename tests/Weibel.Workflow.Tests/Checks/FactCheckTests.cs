using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Review;
using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;
using Weibel.Tests.Shared;
using Weibel.Workflow.Checks;

namespace Weibel.Workflow.Tests.Checks;

/// <summary>Fact check with revision loop and cleanup (AK-5.1 to AK-5.4), with fake models, without cost.</summary>
[Collection(nameof(ActivityTests))]
public class FactCheckTests
{
    private const string Roth = "transcript:1@de";
    private const string Wicki = "transcript:2@de";

    private static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly SourceRegistry Sources = CreateSources();

    private static readonly ResearchFindings Research = new(
        [new Finding("Roth nannte die Schweiz ein stolzes Eisenbahnland.", [SourceId.TryParse(Roth, out var roth) ? roth : null!]),
         new Finding("Wicki verlangte Unterhalt vor Ausbau.", [SourceId.TryParse(Wicki, out var wicki) ? wicki : null!])],
        [], new Coverage(new DateOnly(2019, 12, 2), new DateOnly(2026, 10, 2), false), [], [], []);

    private static SourceRegistry CreateSources()
    {
        var sources = new SourceRegistry();
        sources.Add(new RetrievedSource(new SourceId("transcript:1", "de"), "transcript", null, "Roth David", "S", "NR", null, [], null, ["Die Schweiz ist ein stolzes Eisenbahnland."]));
        sources.Add(new RetrievedSource(new SourceId("transcript:2", "de"), "transcript", null, "Wicki Hans", "RL", "SR", null, [], null, ["Unterhalt vor Ausbau."]));
        return sources;
    }

    private static object S(string text, params string[] sources) => new { text, sources };

    /// <summary>An author answer with the sentences in «Positionen im Rat», one paragraph.</summary>
    private static ChatResponse Draft(params object[] sentences) =>
        FakeChatClient.Text(JsonSerializer.Serialize(new { about = Array.Empty<object>(), status = Array.Empty<object>(), positions = new[] { new { sentences } }, open_points = Array.Empty<object>() }));

    private static ChatResponse Review(params object[] issues) => FakeChatClient.Text(JsonSerializer.Serialize(new { issues }));

    private static readonly ChatResponse Good = Draft(S("Roth nannte die Schweiz «ein stolzes Eisenbahnland».", Roth), S("Wicki verlangte Unterhalt vor Ausbau.", Wicki));

    private sealed record Run(FakeChatClient Author, FakeChatClient? Reviewer, FactCheck Check);

    private static Run Create(FakeChatClient author, FakeChatClient? reviewer)
    {
        var configuration = WeibelConfiguration.Load(TestConfiguration.From());
        var budget = new RunBudget(new BudgetOptions());
        var check = new FactCheck(
            new AuthorAgent(configuration, Sources, budget, author),
            reviewer is null ? null : new ReviewerAgent(configuration, Sources, budget, reviewer),
            Sources);
        return new Run(author, reviewer, check);
    }

    private static string LastMessage(FakeChatClient fake, int request) => fake.Requests[request].Messages.Last().Text;

    [Fact]
    public async Task Without_defects_there_is_no_revision()
    {
        var run = Create(new FakeChatClient(Good), new FakeChatClient(Review()));

        var result = await run.Check.RunAsync(Request, Research, null, null, Token);

        Assert.Single(run.Author.Requests);
        Assert.Single(run.Reviewer!.Requests);
        Assert.True(result.Note.Passed);
        Assert.Equal(0, result.Note.RevisionRounds);
        Assert.Equal([new FactCheckRound(0, 0, 0, 2, 2)], result.Rounds);
        Assert.Equal(1.0, result.CitationValidityBeforeCleanup);
        Assert.Equal(2, result.Briefing.Sentences.Count());
    }

    [Fact]
    public async Task A_deterministic_defect_goes_back_to_the_author_before_the_reviewer_runs()
    {
        var run = Create(new FakeChatClient(Draft(S("Wicki verlangte Unterhalt vor Ausbau.")), Good), new FakeChatClient(Review()));

        var result = await run.Check.RunAsync(Request, Research, null, null, Token);

        Assert.Equal(2, run.Author.Requests.Count);
        Assert.Contains("<daten typ=\"maengel\">\n- Satz ohne gültige Quelle: «Wicki verlangte Unterhalt vor Ausbau.».\n</daten>", LastMessage(run.Author, 1), StringComparison.Ordinal);
        Assert.Single(run.Reviewer!.Requests);
        Assert.Equal([1, 0], result.Rounds.Select(round => round.DeterministicIssues));
        Assert.Equal([null, 0], result.Rounds.Select(round => round.ReviewIssues));
        Assert.True(result.Note.Passed);
        Assert.Equal(1, result.Note.RevisionRounds);
    }

    [Fact]
    public async Task A_reviewer_defect_goes_back_to_the_author()
    {
        var run = Create(
            new FakeChatClient(Draft(S("Roth nannte die Schweiz das beste Eisenbahnland.", Roth)), Good),
            new FakeChatClient(Review(new { sentence = "S1", problem = "Die Quelle sagt «stolzes», nicht «bestes».", severity = "major" }), Review()));

        var result = await run.Check.RunAsync(Request, Research, null, null, Token);

        Assert.Contains("- S1 «Roth nannte die Schweiz das beste Eisenbahnland.»: Die Quelle sagt «stolzes», nicht «bestes». (schwer)", LastMessage(run.Author, 1), StringComparison.Ordinal);
        Assert.Contains("<daten typ=\"vorherige-fassung\">", LastMessage(run.Author, 1), StringComparison.Ordinal);
        Assert.Equal(2, run.Reviewer!.Requests.Count);
        Assert.True(result.Note.Passed);
    }

    [Fact]
    public async Task After_two_rounds_deterministic_defects_are_removed_and_sources_renumbered()
    {
        var bad = Draft(S("Roth sagte «ein schönes Land».", Roth), S("Wicki verlangte Unterhalt vor Ausbau.", Wicki, "transcript:99@de"));
        var run = Create(new FakeChatClient(bad), new FakeChatClient(Review()));

        var result = await run.Check.RunAsync(Request, Research, null, null, Token);

        Assert.Equal(3, run.Author.Requests.Count);
        Assert.Empty(run.Reviewer!.Requests);
        Assert.Equal(2, result.Note.RevisionRounds);
        var removed = Assert.Single(result.Note.RemovedSentences);
        Assert.Equal("Roth sagte «ein schönes Land».", removed.Sentence);
        Assert.Equal([BriefingIssueKind.QuoteNotFound], removed.Reasons);
        Assert.Equal(["transcript:99@de"], result.Note.DroppedSourceIds);
        Assert.False(result.Note.ReviewerCheckedFinal);
        Assert.False(result.Note.Passed);
        var sentence = Assert.Single(result.Briefing.Sentences);
        Assert.Equal(("S1", "Wicki verlangte Unterhalt vor Ausbau."), (sentence.Id, sentence.Text));
        Assert.Equal([1], sentence.Citations);
        Assert.Equal([new Citation(1, new SourceId("transcript:2", "de"))], result.Briefing.Citations);
        Assert.Empty(result.Briefing.Issues);
        Assert.Equal(1.0 / 3, result.CitationValidityBeforeCleanup, 3);
    }

    [Fact]
    public async Task Open_reviewer_defects_stay_in_the_text_and_in_the_note()
    {
        var issue = new { sentence = "S2", problem = "Ungenau wiedergegeben.", severity = "minor" };
        var run = Create(new FakeChatClient(Good), new FakeChatClient(Review(issue)));

        var result = await run.Check.RunAsync(Request, Research, null, null, Token);

        Assert.Equal(3, run.Author.Requests.Count);
        Assert.Equal(3, run.Reviewer!.Requests.Count);
        Assert.Equal(2, result.Briefing.Sentences.Count());
        Assert.Equal([new ReviewIssue("S2", "Wicki verlangte Unterhalt vor Ausbau.", "Ungenau wiedergegeben.", ReviewSeverity.Minor)], result.Note.OpenReviewIssues);
        Assert.True(result.Note.ReviewerCheckedFinal);
        Assert.Empty(result.Note.RemovedSentences);
        Assert.False(result.Note.Passed);
    }

    [Fact]
    public async Task Without_reviewer_only_the_deterministic_check_runs()
    {
        var run = Create(new FakeChatClient(Good), null);

        var result = await run.Check.RunAsync(Request, Research, null, null, Token);

        Assert.Single(run.Author.Requests);
        Assert.False(result.Note.ReviewerUsed);
        Assert.True(result.Note.Passed);
        Assert.Equal([new FactCheckRound(0, 0, null, 2, 2)], result.Rounds);
    }

    [Fact]
    public async Task After_a_rejection_the_comment_goes_along_and_the_rounds_start_again()
    {
        var first = await Create(new FakeChatClient(Good), null).Check.RunAsync(Request, Research, null, null, Token);
        var run = Create(new FakeChatClient(Draft(S("Ohne Quelle."))), null);

        var result = await run.Check.RunAsync(Request, Research, null, new AuthorRevision(first.Briefing, [], "Bitte kürzer."), Token);

        Assert.Equal(3, run.Author.Requests.Count);
        Assert.All(run.Author.Requests, request => Assert.Contains("<kommentar-freigabe>\nBitte kürzer.\n</kommentar-freigabe>", request.Messages.Last().Text, StringComparison.Ordinal));
        Assert.DoesNotContain("<daten typ=\"maengel\">", LastMessage(run.Author, 0), StringComparison.Ordinal);
        Assert.Equal(2, result.Note.RevisionRounds);
        Assert.Empty(result.Briefing.Sentences);
    }

    [Fact]
    public async Task Connections_missing_from_the_perron_results_are_removed()
    {
        var at = new DateTimeOffset(2026, 12, 8, 9, 16, 0, TimeSpan.FromHours(1));
        var connection = new TravelConnection(at, at.AddMinutes(13), "Muri bei Bern", "Bern", 0, []);
        var travel = new TravelPlan(connection, connection with { Departure = at.AddMinutes(-10) }, [], [
            new TravelIssue(TravelIssueKind.NotSeen, TravelRole.Recommended, "Empfehlung 08.12.2026 09:16 → 09:29 steht in keinem Perron-Ergebnis dieses Laufs."),
            new TravelIssue(TravelIssueKind.LaterMissed, TravelRole.Recommended, "Spätere Verbindung übersehen."),
        ], at.AddMinutes(14), []);

        var result = await Create(new FakeChatClient(Good), null).Check.RunAsync(Request, Research, travel, null, Token);

        Assert.Null(result.Travel!.Recommended);
        Assert.NotNull(result.Travel.Alternative);
        Assert.Equal([TravelRole.Recommended], result.Note.RemovedConnections);
        Assert.Equal(2, result.Note.TravelIssues.Count);
        Assert.False(result.Note.Passed);
    }

    [Fact]
    public async Task Rounds_and_cleanup_are_spans_of_one_trace()
    {
        var run = Create(new FakeChatClient(Draft(S("Ohne Quelle.")), Good), new FakeChatClient(Review()));
        using var recorder = new ActivityRecorder();

        using (WeibelTelemetry.Source.StartActivity("test.run"))
        {
            await run.Check.RunAsync(Request, Research, null, null, Token);
        }

        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "test.run");
        var spans = recorder.Completed.Where(activity => activity.TraceId == root.TraceId).ToList();
        var check = Assert.Single(spans, span => span.DisplayName == "factcheck");
        Assert.Equal(1, check.GetTagItem("weibel.factcheck.revision_rounds"));
        Assert.Equal(true, check.GetTagItem("weibel.factcheck.passed"));
        Assert.Equal(2, spans.Count(span => span.DisplayName == "factcheck.round"));
        Assert.Equal(2, spans.Count(span => span.DisplayName == "factcheck.deterministic"));
        Assert.Equal(2, spans.Count(span => span.DisplayName.StartsWith("invoke_agent author", StringComparison.Ordinal)));
        Assert.Single(spans, span => span.DisplayName.StartsWith("invoke_agent reviewer", StringComparison.Ordinal));
        Assert.Single(spans, span => span.DisplayName == "factcheck.cleanup");
    }
}
