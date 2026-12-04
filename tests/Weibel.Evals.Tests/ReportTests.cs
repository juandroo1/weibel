using Weibel.Evals.Results;
using Weibel.Evals.Scenarios;

namespace Weibel.Evals.Tests;

/// <summary>The comparison of the variants (tasks.md 3.5) and the suite <c>test</c>, without runs and without LLM.</summary>
public class ReportTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly Dictionary<string, string> Sonnet = new() { ["single"] = "claude-sonnet-5-5", ["judge"] = "claude-opus-5-5" };

    private static ScenarioResult Run(string scenario, bool passed, decimal cost, double seconds, int repetition = 1, string status = "approved") =>
        new(scenario, repetition, status, null, passed, [CheckResult.Of(CheckTypes.TravelCheck, passed, "zu spät")], CostUsd: cost, DurationSeconds: seconds, LlmCalls: 4);

    private static EvalResults Results(string variant, int repeat = 1, string backend = "claude-code", Dictionary<string, string>? models = null, params ScenarioResult[] runs) =>
        new($"2026120{repeat}-100000", "full", "recorded", variant, backend, models ?? Sonnet, 1.5m, 40, repeat, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, runs, Summaries.Summarize(runs));

    private static IReadOnlyList<Scenario> Scenarios => [EvalFixture.Dev("dev-01"), EvalFixture.Dev("dev-04"), EvalFixture.Dev("dev-07")];

    private static Dictionary<string, EvalResults?> Comparable() => new()
    {
        ["single-agent"] = Results("single-agent", 2, runs: [Run("dev-01", true, 0.15m, 20), Run("dev-01", false, 0.25m, 31, 2), Run("dev-04", true, 0.2m, 25), Run("dev-04", true, 0.2m, 25, 2)]),
        ["workflow-no-reviewer"] = Results("workflow-no-reviewer", 2, runs: [Run("dev-01", true, 0.6m, 55), Run("dev-01", true, 0.6m, 57, 2), Run("dev-04", true, 0.5m, 50), Run("dev-04", true, 0.5m, 52, 2)]),
        ["workflow"] = Results("workflow", 2, runs: [Run("dev-01", true, 0.8m, 90), Run("dev-01", true, 0.9m, 95, 2), Run("dev-04", false, 0.7m, 80), Run("dev-04", true, 0.7m, 81, 2)]),
    };

    [Fact]
    public void The_report_compares_the_variants_paired_per_scenario_with_spreads()
    {
        var report = Report.Render("full", "recorded", Comparable(), Scenarios);

        Assert.Contains("| Kennzahl | single-agent | workflow-no-reviewer | workflow |", report, StringComparison.Ordinal);
        Assert.Contains("| Erfolg | 3/4 (75 %) | 4/4 (100 %) | 3/4 (75 %) |", report, StringComparison.Ordinal);
        Assert.Contains("| `travel_check` | 3/4 | 4/4 | 3/4 |", report, StringComparison.Ordinal);
        Assert.Contains("| Kosten pro Lauf | 0.200 USD | 0.550 USD | 0.775 USD |", report, StringComparison.Ordinal);
        Assert.Contains("| dev-01 | basis | 1/2 · 0.15–0.25 USD · 20–31 s (travel_check) | 2/2 · 0.60 USD · 55–57 s | 2/2 · 0.80–0.90 USD · 90–95 s |", report, StringComparison.Ordinal);
        Assert.Contains("| fr | 1 | 2/2 | 2/2 | 1/2 |", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Warnung", report, StringComparison.Ordinal);

        // Scenarios of the set that did not run in any variant (dev-07) have no row.
        Assert.DoesNotContain("| dev-07 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void The_report_warns_when_the_variants_are_not_comparable()
    {
        var runs = Comparable();
        runs["workflow"] = Results("workflow", 1, "api", new() { ["research"] = "claude-opus-5-5", ["judge"] = "claude-sonnet-5-5" }, Run("dev-01", true, 0.8m, 90));
        runs["workflow-no-reviewer"] = null;

        var report = Report.Render("full", "recorded", runs, Scenarios);

        Assert.Contains("> Warnung: keine Ergebnisse für workflow-no-reviewer.", report, StringComparison.Ordinal);
        Assert.Contains("> Warnung: unterschiedliche Backends", report, StringComparison.Ordinal);
        Assert.Contains("> Warnung: unterschiedliche Anzahl Wiederholungen.", report, StringComparison.Ordinal);
        Assert.Contains("> Warnung: unterschiedliche Szenarien.", report, StringComparison.Ordinal);
        Assert.Contains("> Warnung: die Rollen verwenden unterschiedliche Modelle", report, StringComparison.Ordinal);
        Assert.Contains("> Warnung: unterschiedliche Judge-Modelle.", report, StringComparison.Ordinal);
        Assert.Contains("| Kennzahl | single-agent | workflow |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void A_skipped_scenario_and_a_rejected_intake_show_without_cost()
    {
        var runs = new Dictionary<string, EvalResults?>
        {
            ["single-agent"] = Results("single-agent", runs: [Run("dev-01", true, 0, 0, status: ScenarioResult.SkippedStatus), Run("dev-07", true, 0, 0, status: ScenarioResult.IntakeRejectedStatus)]),
        };

        var report = Report.Render("full", "live", runs, Scenarios);

        Assert.Contains("| dev-01 | basis | übersprungen |", report, StringComparison.Ordinal);
        Assert.Contains("| dev-07 | fehlerhaft | 1/1 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_report_command_reads_the_newest_run_of_each_variant()
    {
        await using var fixture = new EvalFixture();
        var store = new ResultStore(Path.Combine(fixture.EvalsDirectory, "results"));
        foreach (var (_, results) in Comparable())
        {
            store.Write(results! with { Suite = "full" }, new Dictionary<string, string>());
        }

        var output = new StringWriter();
        var exit = await EvalCommand.RunAsync(["report", "--suite", "full", "--mode", "recorded"], output, new StringWriter(), fixture.Configuration(), fixture.Services(), Token);

        Assert.Equal(EvalCommand.Ok, exit);
        var path = Path.Combine(fixture.EvalsDirectory, "results", "report-full-recorded.md");
        Assert.Contains(path, output.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("# Vergleich der Varianten: Suite full, Modus recorded", await File.ReadAllTextAsync(path, Token), StringComparison.Ordinal);
        Assert.Empty(fixture.Handed);
    }

    [Fact]
    public async Task Without_results_the_report_command_fails()
    {
        await using var fixture = new EvalFixture();
        var error = new StringWriter();

        Assert.Equal(EvalCommand.Error, await EvalCommand.RunAsync(["report", "--suite", "full", "--mode", "live"], new StringWriter(), error, fixture.Configuration(), fixture.Services(), Token));
        Assert.Contains("Keine Ergebnisse für Suite full im Modus live.", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_suite_test_runs_the_held_back_set()
    {
        await using var fixture = new EvalFixture();
        var scenarios = Path.Combine(fixture.EvalsDirectory, "scenarios");
        var error = new StringWriter();

        // Without test.jsonl the suite cannot run.
        Assert.Equal(EvalCommand.Error, await EvalCommand.RunAsync(["--suite", "test", "--dry-run"], new StringWriter(), error, fixture.Configuration(), fixture.Services(), Token));
        Assert.Contains($"{ScenarioSet.TestFile} fehlt", error.ToString(), StringComparison.Ordinal);

        var line = File.ReadLines(Path.Combine(scenarios, ScenarioSet.DevFile)).Single(text => text.Contains("\"dev-07\"", StringComparison.Ordinal));
        await File.WriteAllTextAsync(Path.Combine(scenarios, ScenarioSet.TestFile), line.Replace("\"dev-07\"", "\"test-01\"", StringComparison.Ordinal).Replace(", \"smoke\"", "", StringComparison.Ordinal) + "\n", Token);
        var output = new StringWriter();

        Assert.Equal(EvalCommand.Ok, await EvalCommand.RunAsync(["--suite", "test"], output, new StringWriter(), fixture.Configuration(), fixture.Services(), Token));
        Assert.Contains("Suite test (1 Szenarien)", output.ToString(), StringComparison.Ordinal);
        Assert.True(Directory.Exists(Path.Combine(fixture.EvalsDirectory, "results", "test-recorded-workflow")));
        Assert.Empty(fixture.Handed);
    }
}
