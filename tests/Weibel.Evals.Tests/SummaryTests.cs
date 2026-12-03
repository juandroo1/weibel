using Microsoft.Extensions.Configuration;

using Weibel.Core.Configuration;
using Weibel.Evals.Results;
using Weibel.Evals.Scenarios;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Tests;

/// <summary>Metrics, comparison (AK-10.2) and the estimate of <c>--dry-run</c> (AK-10.3), without runs.</summary>
public class SummaryTests
{
    private static ScenarioResult Run(string scenario, bool passed, decimal cost = 0.5m, double seconds = 30, int repetition = 1, string status = "approved") =>
        new(scenario, repetition, status, null, passed, [CheckResult.Of(CheckTypes.WithinBudget, passed, "Budget")], CostUsd: cost, DurationSeconds: seconds, LlmCalls: 6);

    private static EvalResults Results(string id, params ScenarioResult[] runs) =>
        new(id, "smoke", "recorded", "workflow", "claude-code", new Dictionary<string, string>(), 1.5m, 40, 1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, runs, Summaries.Summarize(runs));

    [Fact]
    public void Latency_percentiles_use_the_nearest_rank_of_the_runs_with_a_workflow()
    {
        var summary = Summaries.Summarize([Run("a", true, seconds: 10), Run("b", true, seconds: 40), Run("c", false, seconds: 20), Run("d", true, seconds: 0, status: ScenarioResult.IntakeRejectedStatus), Run("e", true, status: ScenarioResult.SkippedStatus)]);

        Assert.Equal((4, 3, 0.75), (summary.Runs, summary.Passed, summary.SuccessRate));
        Assert.Equal((20, 40), (summary.LatencyP50Seconds, summary.LatencyP95Seconds));
        Assert.Equal(new CheckTally(3, 1, 0), summary.Checks[CheckTypes.WithinBudget]);
        Assert.Equal(0, Summaries.Percentile([], 0.5));
    }

    [Fact]
    public void Repetitions_give_the_spread_of_a_scenario()
    {
        var summary = Summaries.Summarize([Run("a", true, 0.4m, 20, 1), Run("a", false, 0.7m, 35, 2)]);

        Assert.Equal(new ScenarioSummary("a", 2, 1, 0.4m, 0.7m, 20, 35), Assert.Single(summary.Scenarios));
    }

    [Fact]
    public void The_comparison_names_every_scenario_that_changed()
    {
        var previous = Results("1", Run("a", true), Run("b", false), Run("c", true, cost: 0.4m));
        var current = Results("2", Run("a", false), Run("b", true), Run("c", true, cost: 0.4m), Run("d", true, cost: 1.0m));

        var comparison = Summaries.Compare(current, previous);

        Assert.Equal("1", comparison.Previous);
        Assert.Equal(
            [new ScenarioChange("a", "1/1", "0/1", "schlechter"), new ScenarioChange("b", "0/1", "1/1", "besser"), new ScenarioChange("d", "–", "1/1", "neu")],
            comparison.Changes);
        Assert.Equal(0.083, comparison.SuccessRateDelta);
        Assert.Equal(0.1333m, comparison.CostPerRunDeltaUsd);
    }

    [Fact]
    public void The_estimate_takes_the_previous_cost_otherwise_a_flat_rate_and_nothing_for_the_intake()
    {
        var scenarios = new[] { "dev-01", "dev-02", "dev-05", "dev-07", "dev-11" }.Select(EvalFixture.Dev).ToList();
        var previous = Results("1", Run("dev-01", true, cost: 0.55m), Run("dev-01", true, cost: 0.65m, repetition: 2));

        var estimate = CostEstimate.Create(scenarios, RunVariant.Workflow, EvalMode.Recorded, 2, previous, new BudgetOptions());

        Assert.Equal(
            [
                new CostLine("dev-01", CostEstimate.FromPrevious, 0.85m, 2),
                new CostLine("dev-02", CostEstimate.Flat, 1.45m, 2),
                new CostLine("dev-05", CostEstimate.Flat, 1.75m, 2),
                new CostLine("dev-07", CostEstimate.NoLlm, 0m, 2),
                new CostLine("dev-11", CostEstimate.Flat, 0.10m, 2),
            ],
            estimate.Lines);
        // Judge: 0.25 USD flat for dev-01, dev-02 and dev-05; its own budget raises the upper bound.
        Assert.Equal(8.30m, estimate.TotalUsd);
        Assert.Equal(21.00m, estimate.UpperBoundUsd);
        Assert.Contains("Geschätzt: 8.30 USD mit Judge · höchstens 21.00 USD", estimate.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public void Live_estimates_nothing_for_injection_and_outage()
    {
        var estimate = CostEstimate.Create([EvalFixture.Dev("dev-09"), EvalFixture.Dev("dev-01")], RunVariant.SingleAgent, EvalMode.Live, 1, null, new BudgetOptions());

        Assert.Equal([new CostLine("dev-09", CostEstimate.NotRun, 0m, 0), new CostLine("dev-01", CostEstimate.Flat, 0.85m, 1)], estimate.Lines);
    }

    [Fact]
    public async Task A_judge_with_the_model_of_a_role_gives_a_warning()
    {
        await using var fixture = new EvalFixture();
        var configuration = new ConfigurationBuilder()
            .AddConfiguration(fixture.Configuration())
            .AddInMemoryCollection([KeyValuePair.Create<string, string?>("WEIBEL_MODEL_JUDGE", "claude-sonnet-5-5")])
            .Build();
        var output = new StringWriter();

        Assert.Equal(EvalCommand.Ok, await EvalCommand.RunAsync(["--dry-run"], output, new StringWriter(), configuration, fixture.Services(), TestContext.Current.CancellationToken));
        Assert.Contains("Warnung: Der Judge (claude-sonnet-5-5) verwendet dasselbe Modell wie eine Rolle", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dry_run_prints_the_estimate_and_writes_nothing()
    {
        await using var fixture = new EvalFixture();
        var output = new StringWriter();

        var exit = await EvalCommand.RunAsync(["--suite", "full", "--variant", "single-agent", "--dry-run"], output, new StringWriter(), fixture.Configuration(), fixture.Services(), TestContext.Current.CancellationToken);

        Assert.Equal(EvalCommand.Ok, exit);
        Assert.Contains("Suite full (12 Szenarien) · Modus recorded · Variante single-agent", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Kein LLM-Aufruf.", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(fixture.Handed);
        Assert.False(Directory.Exists(Path.Combine(fixture.EvalsDirectory, "results")));
    }
}
