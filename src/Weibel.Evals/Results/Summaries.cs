using System.Globalization;

using Weibel.Evals.Scenarios;

namespace Weibel.Evals.Results;

/// <summary>The metrics of plan.md, section 8, over the counted runs, and the comparison with a previous eval run.</summary>
public static class Summaries
{
    public static EvalSummary Summarize(IReadOnlyList<ScenarioResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        var counted = results.Where(result => result.Counted).ToList();
        var ran = counted.Where(result => result.Ran).ToList();
        var checks = CheckTypes.All
            .Select(type => (type, outcomes: counted.SelectMany(result => result.Checks).Where(check => check.Type == type).Select(check => check.Outcome).ToList()))
            .Where(item => item.outcomes.Count > 0)
            .ToDictionary(
                item => item.type,
                item => new CheckTally(
                    item.outcomes.Count(outcome => outcome == CheckOutcome.Passed),
                    item.outcomes.Count(outcome => outcome == CheckOutcome.Failed),
                    item.outcomes.Count(outcome => outcome == CheckOutcome.Skipped)));
        var durations = ran.Select(result => result.DurationSeconds).ToList();
        var scenarios = counted.GroupBy(result => result.Scenario, StringComparer.Ordinal)
            .Select(group => new ScenarioSummary(
                group.Key,
                group.Count(),
                group.Count(result => result.Passed),
                group.Min(result => result.CostUsd),
                group.Max(result => result.CostUsd),
                group.Min(result => result.DurationSeconds),
                group.Max(result => result.DurationSeconds)))
            .ToList();
        var passed = counted.Count(result => result.Passed);
        var judged = counted.Where(result => result.Judge is not null).Select(result => result.Judge!).ToList();
        return new EvalSummary(
            counted.Count,
            passed,
            counted.Count == 0 ? 0 : Math.Round((double)passed / counted.Count, 3),
            checks,
            counted.Sum(result => result.RevisionRounds),
            counted.Sum(result => result.LlmCalls),
            counted.Sum(result => result.InputTokens),
            counted.Sum(result => result.OutputTokens),
            counted.Sum(result => result.CostUsd),
            Percentile(durations, 0.50),
            Percentile(durations, 0.95),
            counted.Sum(result => result.FixtureMisses),
            counted.Count(result => result.BudgetExceeded),
            scenarios,
            judged.Count == 0 ? null : Math.Round(judged.Average(judge => judge.Faithfulness), 3),
            judged.Count,
            judged.Sum(judge => judge.Usage.LlmCalls),
            judged.Sum(judge => judge.Usage.CostUsd));
    }

    /// <summary>Nearest-rank percentile; 0 without values.</summary>
    public static double Percentile(IReadOnlyList<double> values, double share)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.Order().ToList();
        var rank = (int)Math.Ceiling(share * sorted.Count);
        return sorted[Math.Clamp(rank, 1, sorted.Count) - 1];
    }

    /// <summary>Per scenario: passed more or less often; overall: success rate, mean cost, calls and median latency (AK-10.2).</summary>
    public static Comparison Compare(EvalResults current, EvalResults previous)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(previous);
        var before = previous.Summary.Scenarios.ToDictionary(scenario => scenario.Scenario, StringComparer.Ordinal);
        var changes = new List<ScenarioChange>();
        foreach (var scenario in current.Summary.Scenarios)
        {
            if (!before.TryGetValue(scenario.Scenario, out var old))
            {
                changes.Add(new ScenarioChange(scenario.Scenario, "–", Rate(scenario), "neu"));
                continue;
            }

            var now = (double)scenario.Passed / scenario.Runs;
            var then = (double)old.Passed / old.Runs;
            if (now > then)
            {
                changes.Add(new ScenarioChange(scenario.Scenario, Rate(old), Rate(scenario), "besser"));
            }
            else if (now < then)
            {
                changes.Add(new ScenarioChange(scenario.Scenario, Rate(old), Rate(scenario), "schlechter"));
            }
        }

        return new Comparison(
            previous.Id,
            Math.Round(current.Summary.SuccessRate - previous.Summary.SuccessRate, 3),
            Math.Round(PerRun(current.Summary.CostUsd, current.Summary.Runs) - PerRun(previous.Summary.CostUsd, previous.Summary.Runs), 4),
            Math.Round(PerRun(current.Summary.LlmCalls, current.Summary.Runs) - PerRun(previous.Summary.LlmCalls, previous.Summary.Runs), 2),
            Math.Round(current.Summary.LatencyP50Seconds - previous.Summary.LatencyP50Seconds, 3),
            changes,
            current.Summary.MeanFaithfulness is { } faithful && previous.Summary.MeanFaithfulness is { } earlier ? Math.Round(faithful - earlier, 3) : null);
    }

    private static string Rate(ScenarioSummary scenario) => string.Create(CultureInfo.InvariantCulture, $"{scenario.Passed}/{scenario.Runs}");

    private static decimal PerRun(decimal total, int runs) => runs == 0 ? 0 : total / runs;

    private static double PerRun(int total, int runs) => runs == 0 ? 0 : (double)total / runs;
}
