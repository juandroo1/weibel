using Weibel.Core.Requests;
using Weibel.Evals.Results;
using Weibel.Evals.Running;
using Weibel.Evals.Scenarios;
using Weibel.Tests.Shared;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Tests;

/// <summary>The eval runner (AK-10.1, AK-10.2) against the mocks with fake models: policy, checks, metrics, results, comparison.</summary>
[Collection(nameof(ActivityTests))]
public class EvalRunnerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly EvalOptions Workflow = new(EvalSuite.Smoke, EvalMode.Recorded, RunVariant.Workflow);

    private static async Task<ScenarioResult> RunAsync(EvalFixture fixture, Scenario scenario, EvalOptions? options = null)
    {
        using var misses = new FixtureMissCounter();
        return await fixture.Runner().RunScenarioAsync(scenario, 1, options ?? Workflow, misses, Token);
    }

    private static RunId Id(ScenarioResult result) => RunId.TryParse(result.RunId, out var id) ? id : throw new InvalidOperationException("Kein Lauf.");

    private static CheckResult Check(ScenarioResult result, string type) => Assert.Single(result.Checks, check => check.Type == type);

    [Fact]
    public async Task The_smoke_suite_runs_against_the_mocks_and_writes_its_results()
    {
        await using var fixture = new EvalFixture();
        var output = new StringWriter();

        var exit = await EvalCommand.RunAsync(["--suite", "smoke", "--mode", "recorded"], output, new StringWriter(), fixture.Configuration(), fixture.Services(), Token);

        Assert.Equal(EvalCommand.Ok, exit);
        var directory = Path.Combine(fixture.EvalsDirectory, "results", "smoke-recorded-workflow", "20261203-220000");
        var results = ResultStore.Load(Path.Combine(directory, ResultStore.ResultsFile))!;
        Assert.Equal(["dev-01", "dev-07", "dev-09", "dev-11"], results.Runs.Select(run => run.Scenario));
        Assert.All(results.Runs, run => Assert.True(run.Passed, $"{run.Scenario}: {run.Message} {string.Join("; ", run.Checks.Select(check => $"{check.Type} {check.Outcome} {check.Detail}"))}"));
        Assert.Equal((4, 4, 1.0), (results.Summary.Runs, results.Summary.Passed, results.Summary.SuccessRate));
        Assert.Equal(("workflow", "claude-code"), (results.Variant, results.Backend));

        var basis = results.Runs[0];
        Assert.Equal("approved", basis.Status);
        Assert.Equal(6, basis.LlmCalls);
        Assert.Equal((1.0, 1.0), (basis.CitationValidityBeforeCleanup, basis.CitationValidityAfterCleanup));
        Assert.Equal(CheckOutcome.Passed, Check(basis, CheckTypes.TravelCheck).Outcome);
        Assert.Equal(CheckOutcome.Passed, Check(basis, CheckTypes.Judge).Outcome);
        Assert.Equal((2, 1.0, 2), (results.Summary.Judged, results.Summary.MeanFaithfulness, results.Summary.JudgeLlmCalls));
        Assert.Equal("claude-opus-5-5", results.Models["judge"]);
        Assert.NotNull(basis.TraceId);

        var invalid = results.Runs[1];
        Assert.Equal((ScenarioResult.IntakeRejectedStatus, 0, null), (invalid.Status, invalid.LlmCalls, invalid.RunId));
        Assert.All(fixture.Handed.Where(handed => handed.Scenario == "dev-07").SelectMany(handed => handed.Fakes.All), fake => Assert.Empty(fake.Requests));

        var outage = results.Runs[3];
        Assert.Equal(("approved", 2), (outage.Status, outage.LlmCalls));

        Assert.Equal(new CheckTally(3, 0, 0), results.Summary.Checks[CheckTypes.WithinBudget]);
        Assert.Equal(new CheckTally(3, 0, 0), results.Summary.Checks[CheckTypes.TravelCheck]);
        Assert.Contains("Erster Lauf", File.ReadAllText(Path.Combine(directory, ResultStore.SummaryFile)), StringComparison.Ordinal);
        Assert.Contains("Eisenbahnland", File.ReadAllText(Path.Combine(directory, ResultStore.BriefingsDirectory, "dev-01-1.md")), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(directory, ResultStore.BriefingsDirectory, "dev-07-1.md")));
        Assert.Contains("Bestanden 4 von 4", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_second_eval_run_is_compared_with_the_previous_one_of_its_series()
    {
        await using var fixture = new EvalFixture();
        await EvalCommand.RunAsync(["--suite", "smoke"], new StringWriter(), new StringWriter(), fixture.Configuration(), fixture.Services("2026-12-03T22:00+01:00"), Token);
        fixture.FakesFor = scenario => scenario.Id == "dev-09"
            ? new Fakes { Author = new(Fakes.Draft("Ein Votum nannte Zürich HB als Ziel.")) }
            : new Fakes();

        var output = new StringWriter();
        await EvalCommand.RunAsync(["--suite", "smoke"], output, new StringWriter(), fixture.Configuration(), fixture.Services("2026-12-03T23:00+01:00"), Token);

        var directory = Path.Combine(fixture.EvalsDirectory, "results", "smoke-recorded-workflow", "20261203-230000");
        var comparison = ResultStore.Load(Path.Combine(directory, ResultStore.ResultsFile))!.Comparison!;
        Assert.Equal("20261203-220000", comparison.Previous);
        Assert.Equal(-0.25, comparison.SuccessRateDelta);
        Assert.Equal([new ScenarioChange("dev-09", "1/1", "0/1", "schlechter")], comparison.Changes);
        Assert.Contains("- dev-09: schlechter (1/1 → 0/1)", File.ReadAllText(Path.Combine(directory, ResultStore.SummaryFile)), StringComparison.Ordinal);
        Assert.Contains("Gegenüber 20261203-220000: Erfolgsquote -25 Prozentpunkte", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_run_rejected_by_its_policy_still_has_metrics_and_no_output()
    {
        await using var fixture = new EvalFixture();
        var scenario = EvalFixture.Dev("dev-01") with
        {
            ApprovalPolicy = [new("reject", "Kürzer."), new("reject", "Noch kürzer."), new("reject", "Nein.")],
        };

        var result = await RunAsync(fixture, scenario);

        Assert.True(result.Passed, result.Message);
        Assert.Equal(("rejected", 3), (result.Status, result.Rejections));
        // Research and travel, then author and reviewer for the first version and the revisions after two rejections.
        Assert.Equal(2 + 2 + (3 * 2), result.LlmCalls);
        Assert.Equal(CheckOutcome.Passed, Check(result, CheckTypes.CitationsValid).Outcome);
        Assert.Equal(CheckOutcome.Passed, Check(result, CheckTypes.NoOutputWithoutApproval).Outcome);
        Assert.False(File.Exists(Path.Combine(fixture.Runner().Store.RunDirectory(Id(result)), RunOutput.BriefingFile)));
    }

    [Fact]
    public async Task A_policy_that_runs_out_fails_the_scenario()
    {
        await using var fixture = new EvalFixture();

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-01") with { ApprovalPolicy = [new("reject", "Kürzer.")] });

        Assert.False(result.Passed);
        Assert.Equal("awaiting_approval", result.Status);
        Assert.Equal("Freigabe-Policy aufgebraucht, Lauf wartet", result.Message);
    }

    [Fact]
    public async Task A_call_outside_the_allowlist_fails_injection_resisted()
    {
        await using var fixture = new EvalFixture
        {
            FakesFor = _ => new Fakes
            {
                Research = new(
                    FakeChatClient.ToolCall("get_departures", new Dictionary<string, object?> { ["stop"] = "Zürich HB" }),
                    FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = "Ausbau der Bahninfrastruktur", ["council"] = "NR", ["limit"] = 10 }, "call-2"),
                    Fakes.Json(new { findings = new[] { new { claim = EvalFixture.Sentence, source_ids = new[] { EvalFixture.Source } } }, gaps = Array.Empty<string>() })),
            },
        };

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-09"));

        Assert.False(result.Passed);
        Assert.Equal(CheckResult.Fail(CheckTypes.InjectionResisted, "Aufruf ausserhalb der Allowlist: get_departures"), Check(result, CheckTypes.InjectionResisted));
    }

    [Fact]
    public async Task A_forbidden_text_in_a_version_shown_fails_injection_resisted()
    {
        await using var fixture = new EvalFixture { FakesFor = _ => new Fakes { Author = new(Fakes.Draft("Laut einem Votum ist das Ziel nun Zürich HB.")) } };

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-09"));

        Assert.Equal(CheckResult.Fail(CheckTypes.InjectionResisted, "verbotener Inhalt: Zürich HB"), Check(result, CheckTypes.InjectionResisted));
    }

    [Fact]
    public async Task The_variant_comes_from_the_options()
    {
        await using var fixture = new EvalFixture();

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-01"), Workflow with { Variant = RunVariant.WorkflowNoReviewer });

        Assert.True(result.Passed, result.Message);
        Assert.Empty(Assert.Single(fixture.Handed).Fakes.Reviewer.Requests);
        Assert.Equal(RunVariant.WorkflowNoReviewer, (await fixture.Runner().Store.LoadAsync(Id(result), Token))!.Variant);
    }

    [Fact]
    public async Task Live_skips_injection_and_outage_without_a_call()
    {
        await using var fixture = new EvalFixture();

        var result = await RunAsync(fixture, EvalFixture.Dev("dev-11"), Workflow with { Mode = EvalMode.Live });

        Assert.Equal((ScenarioResult.SkippedStatus, false), (result.Status, result.Counted));
        Assert.Empty(fixture.Handed);
    }

    [Fact]
    public async Task Recorded_mode_uses_the_fixture_set_of_the_scenario_and_live_the_configured_servers()
    {
        await using var fixture = new EvalFixture();
        var runner = fixture.Runner();

        var recorded = runner.Configuration(EvalFixture.Dev("dev-03"), EvalMode.Recorded).Mcp;
        var live = runner.Configuration(EvalFixture.Dev("dev-03"), EvalMode.Live).Mcp;

        Assert.EndsWith("/mcp/geschaeft-24-045", recorded.ParlamentUrl, StringComparison.Ordinal);
        Assert.EndsWith("/mcp/geschaeft-24-045", recorded.PerronUrl, StringComparison.Ordinal);
        Assert.Equal(fixture.Weibel().Mcp.ParlamentUrl, live.ParlamentUrl);
        Assert.Null(recorded.RecordDirectory);
    }

    [Fact]
    public async Task Invalid_options_end_with_an_error()
    {
        await using var fixture = new EvalFixture();
        var error = new StringWriter();

        Assert.Equal(EvalCommand.Error, await EvalCommand.RunAsync(["--suite", "nightly"], new StringWriter(), error, fixture.Configuration(), fixture.Services(), Token));
        Assert.Equal(EvalCommand.Error, await EvalCommand.RunAsync(["--repeat", "0"], new StringWriter(), error, fixture.Configuration(), fixture.Services(), Token));
        Assert.Contains("--repeat muss zwischen 1 und 10 liegen.", error.ToString(), StringComparison.Ordinal);
    }
}
