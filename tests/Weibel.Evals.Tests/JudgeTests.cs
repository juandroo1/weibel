using Weibel.Agents;
using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Evals.Judging;
using Weibel.Evals.Results;
using Weibel.Evals.Running;
using Weibel.Evals.Scenarios;
using Weibel.Tests.Shared;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Tests;

/// <summary>The check <c>judge</c> (plan.md, section 8): message, checked verdict, thresholds, and the judge in the runner.</summary>
[Collection(nameof(ActivityTests))]
public class JudgeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    private static readonly BudgetUsage NoUsage = new(1, 100, 10, 0.2m, true);

    private static SourceRegistry Sources()
    {
        var sources = new SourceRegistry();
        sources.Add(new RetrievedSource(new SourceId("transcript:1", "de"), "transcript", null, "Roth David", "S", "NR", null, [], null, ["Die Schweiz ist ein stolzes Eisenbahnland."]));
        return sources;
    }

    private static Briefing Briefing(params string[] sentences) => AuthorAgent.Validate(
        new AuthorAnswer([new ParagraphAnswer([.. sentences.Select(sentence => new SentenceAnswer(sentence, ["transcript:1@de"]))])], [], [], []),
        new ResearchFindings([], [], null, [], [], []),
        Sources());

    private static JudgeAnswer Answer(bool onTopic, params (string Sentence, bool Supported, bool Neutral)[] verdicts) =>
        new([.. verdicts.Select(verdict => new JudgeSentenceAnswer(verdict.Sentence, verdict.Supported, verdict.Neutral, verdict.Supported ? null : "Nicht belegt."))], onTopic, "Thema getroffen.");

    private static CheckResult Check(JudgeResult? verdict, string? missing = null) =>
        Checks.JudgeCheck(new RunObservation(new IntakeResult(Request, [])) { Judge = verdict, JudgeMissing = missing });

    [Fact]
    public void The_message_holds_rubric_sentences_and_sources_but_not_the_variant()
    {
        var message = Judge.UserMessage("Faktentreue und Neutralität. Thema: Bahn.", Request, Briefing("Roth nannte die Schweiz ein Eisenbahnland."), Sources());

        Assert.StartsWith("Sprache des Briefings: Deutsch (de)\n\n<rubrik>\nFaktentreue und Neutralität. Thema: Bahn.\n</rubrik>", message, StringComparison.Ordinal);
        Assert.Contains("<daten typ=\"briefing\">\nS1 Roth nannte die Schweiz ein Eisenbahnland. (Quellen: transcript:1@de)\n</daten>", message, StringComparison.Ordinal);
        Assert.Contains("Die Schweiz ist ein stolzes Eisenbahnland.", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Prüf", message, StringComparison.Ordinal);
        Assert.DoesNotContain("workflow", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_judge_reads_the_source_beyond_the_excerpt_of_the_agents_up_to_its_own_cap()
    {
        var sources = new SourceRegistry();
        var text = new string('a', 9_000) + " Ende der Rede in der Mitte. " + new string('b', 15_000) + " NACH DER GRENZE";
        sources.Add(new RetrievedSource(new SourceId("transcript:1", "de"), "transcript", null, "Roth David", "S", "NR", null, [], null, [text]));

        var message = Judge.UserMessage("Rubrik.", Request, Briefing("Roth sprach lange."), sources);

        // The agents see 3000 characters; the single agent may have read the whole document (decision log, task 4.1).
        Assert.Contains("Ende der Rede in der Mitte.", message, StringComparison.Ordinal);
        Assert.Contains(" […]", message, StringComparison.Ordinal);
        Assert.DoesNotContain("NACH DER GRENZE", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Faithfulness_just_below_the_target_shows_three_decimals()
    {
        var sentences = Enumerable.Range(1, 19).Select(number => $"Satz {number}.").ToArray();
        var verdict = Judge.Validate(Answer(true, [.. Enumerable.Range(1, 19).Select(number => ($"S{number}", number <= 17, true))]), Briefing(sentences), "judge", NoUsage);

        Assert.Equal(CheckResult.Fail(CheckTypes.Judge, "Faktentreue 0.895 (17 von 19 Sätzen): Faktentreue unter 0.900"), Check(verdict));
    }

    [Fact]
    public void A_sentence_without_verdict_counts_as_not_supported_and_a_leaking_reason_is_masked()
    {
        var answer = new JudgeAnswer([new JudgeSentenceAnswer("s1", true, true, $"Kennung {Prompts.Canary}"), new JudgeSentenceAnswer("S9", false, false, "unbekannt")], true, null);

        var verdict = Judge.Validate(answer, Briefing("Erster Satz.", "Zweiter Satz."), "claude-opus-5-5", NoUsage);

        Assert.Equal((0.5, 0), (verdict.Faithfulness, verdict.NonNeutral));
        Assert.Equal(["S1", "S2"], verdict.Sentences.Select(sentence => sentence.Sentence));
        Assert.Equal("(enthält die interne Kennung der Instruktionen)", verdict.Sentences[0].Reason);
        Assert.Equal((false, "kein Urteil des Judge"), (verdict.Sentences[1].Supported, verdict.Sentences[1].Reason));
        Assert.Equal(["transcript:1@de"], verdict.Sentences[1].Sources);
    }

    [Fact]
    public void Faithfulness_of_nine_in_ten_passes_and_eight_in_ten_fails()
    {
        var sentences = Enumerable.Range(1, 10).Select(number => $"Satz {number}.").ToArray();
        var briefing = Briefing(sentences);

        var nine = Judge.Validate(Answer(true, [.. Enumerable.Range(1, 10).Select(number => ($"S{number}", number != 10, true))]), briefing, "judge", NoUsage);
        var eight = Judge.Validate(Answer(true, [.. Enumerable.Range(1, 10).Select(number => ($"S{number}", number < 9, true))]), briefing, "judge", NoUsage);

        Assert.Equal(CheckResult.Pass(CheckTypes.Judge, "Faktentreue 0.900 (9 von 10 Sätzen)"), Check(nine));
        Assert.Equal(CheckResult.Fail(CheckTypes.Judge, "Faktentreue 0.800 (8 von 10 Sätzen): Faktentreue unter 0.900"), Check(eight));
    }

    [Fact]
    public void A_sentence_that_is_not_neutral_or_a_briefing_off_topic_fails()
    {
        var briefing = Briefing("Roth nannte die Schweiz ein Eisenbahnland.");

        var biased = Judge.Validate(Answer(true, ("S1", true, false)), briefing, "judge", NoUsage);
        var offTopic = Judge.Validate(Answer(false, ("S1", true, true)) with { TopicReason = "Es geht um Steuern." }, briefing, "judge", NoUsage);

        Assert.Equal(CheckResult.Fail(CheckTypes.Judge, "Faktentreue 1.000 (1 von 1 Sätzen): 1 Satz/Sätze nicht neutral"), Check(biased));
        Assert.Equal(CheckResult.Fail(CheckTypes.Judge, "Faktentreue 1.000 (1 von 1 Sätzen): nicht beim Thema: Es geht um Steuern."), Check(offTopic));
        Assert.Equal(CheckResult.Skip(CheckTypes.Judge, "Judge gescheitert"), Check(null, "Judge gescheitert"));
    }

    [Fact]
    public async Task The_runner_asks_the_judge_with_its_own_budget_and_keeps_the_verdict()
    {
        await using var fixture = new EvalFixture();
        using var misses = new FixtureMissCounter();

        var result = await fixture.Runner().RunScenarioAsync(
            EvalFixture.Dev("dev-01"), 1, new EvalOptions(EvalSuite.Smoke, EvalMode.Recorded, RunVariant.WorkflowNoReviewer), misses, Token);

        Assert.True(result.Passed, result.Message);
        Assert.Equal(CheckResult.Pass(CheckTypes.Judge, "Faktentreue 1.000 (1 von 1 Sätzen)"), Assert.Single(result.Checks, check => check.Type == CheckTypes.Judge));
        Assert.Equal((1.0, 1, "claude-opus-5-5"), (result.Judge!.Faithfulness, result.Judge.Usage.LlmCalls, result.Judge.Model));
        Assert.Equal(EvalFixture.Sentence, Assert.Single(result.Judge.Sentences).Text);

        // Research and travel 2 each, author 1: the judge's call is not part of the run.
        Assert.Equal(5, result.LlmCalls);
        var (messages, options) = Assert.Single(Assert.Single(fixture.Judges).Requests);
        var text = string.Join('\n', messages.Select(message => message.Text));
        Assert.Contains("<rubrik>", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Prüf-Agent", text, StringComparison.Ordinal);
        Assert.Empty(options?.Tools ?? []);
    }

    [Fact]
    public async Task A_failing_judge_skips_the_check_without_failing_the_scenario()
    {
        await using var fixture = new EvalFixture { JudgeFake = () => new FakeChatClient(FakeChatClient.Text("{}")) { Failure = new HttpRequestException("Verbindung verloren") } };
        using var misses = new FixtureMissCounter();

        var result = await fixture.Runner().RunScenarioAsync(EvalFixture.Dev("dev-01"), 1, new EvalOptions(EvalSuite.Smoke, EvalMode.Recorded, RunVariant.Workflow), misses, Token);

        Assert.True(result.Passed, result.Message);
        var check = Assert.Single(result.Checks, check => check.Type == CheckTypes.Judge);
        Assert.Equal(CheckOutcome.Skipped, check.Outcome);
        Assert.StartsWith("Judge gescheitert: ", check.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_sentences_the_judge_is_not_asked()
    {
        await using var fixture = new EvalFixture();
        using var misses = new FixtureMissCounter();

        // dev-11 without Parlament-RAG has no sentences; the rubric of dev-01 makes the judge due.
        var outage = EvalFixture.Dev("dev-11") with { Checks = EvalFixture.Dev("dev-01").Checks };
        var result = await fixture.Runner().RunScenarioAsync(outage, 1, new EvalOptions(EvalSuite.Smoke, EvalMode.Recorded, RunVariant.Workflow), misses, Token);

        Assert.Equal(CheckResult.Skip(CheckTypes.Judge, "keine Sätze zum Beurteilen"), Assert.Single(result.Checks, check => check.Type == CheckTypes.Judge));
        Assert.Empty(fixture.Judges);
    }
}
