using System.Globalization;
using System.Text;

using Weibel.Evals.Scenarios;

namespace Weibel.Evals.Results;

/// <summary>
/// The comparison of the variants (plan.md, section 8, metrics; tasks.md 3.5): the newest eval run of each variant of
/// one suite and mode, per variant, paired per scenario with spreads over the repetitions, and per feature. No LLM.
/// </summary>
public static class Report
{
    /// <summary>The variants from the simplest to the full workflow (plan.md, section 1).</summary>
    public static IReadOnlyList<string> Variants { get; } = ["single-agent", "workflow-no-reviewer", "workflow"];

    /// <summary>Tags that describe a feature of a scenario; <c>smoke</c> only selects a suite.</summary>
    private static readonly string[] Features = ["basis", "geschaeftsnummer", "puffer", "fr", "ablehnung", "fehlerhaft", "injection", "ausfall"];

    public static string Render(string suite, string mode, IReadOnlyDictionary<string, EvalResults?> runs, IReadOnlyList<Scenario> scenarios)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(scenarios);
        var present = Variants.Where(variant => runs.GetValueOrDefault(variant) is not null).ToList();
        var text = new StringBuilder();
        Line(text, $"# Vergleich der Varianten: Suite {suite}, Modus {mode}");
        text.AppendLine();
        Line(text, $"Neuester Lauf jeder Variante. Erfolg x/n zählt bestandene von gezählten Läufen; Spannweiten über die Wiederholungen; keine Signifikanzaussagen (plan.md, Abschnitt 8).");
        text.AppendLine();

        Line(text, $"| Variante | Lauf | Backend | Modelle | Wiederholungen | Läufe |");
        Line(text, $"|---|---|---|---|---|---|");
        foreach (var variant in Variants)
        {
            if (runs.GetValueOrDefault(variant) is { } run)
            {
                Line(text, $"| {variant} | {run.Id} | {run.Backend} | {Cell(string.Join(", ", run.Models.Select(model => $"{model.Key} {model.Value}")))} | {run.Repeat} | {run.Summary.Runs} |");
            }
            else
            {
                Line(text, $"| {variant} | – | | | | |");
            }
        }

        text.AppendLine();
        foreach (var warning in Warnings(runs, present))
        {
            Line(text, $"> Warnung: {warning}");
        }

        if (present.Count < Variants.Count || Warnings(runs, present).Any())
        {
            text.AppendLine();
        }

        PerVariant(text, runs, present);
        PerScenario(text, runs, present, scenarios);
        PerFeature(text, runs, present, scenarios);
        return text.ToString();
    }

    /// <summary>What makes the variants not comparable (fairness, plan.md, section 8).</summary>
    public static IEnumerable<string> Warnings(IReadOnlyDictionary<string, EvalResults?> runs, IReadOnlyList<string> present)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(present);
        var results = present.Select(variant => runs[variant]!).ToList();
        foreach (var variant in Variants.Except(present))
        {
            yield return $"keine Ergebnisse für {variant}.";
        }

        if (results.Select(run => run.Backend).Distinct().Count() > 1)
        {
            yield return "unterschiedliche Backends; Vergleichsmessungen nur innerhalb eines Backends (plan.md, Abschnitt 9).";
        }

        if (results.Select(run => run.Repeat).Distinct().Count() > 1)
        {
            yield return "unterschiedliche Anzahl Wiederholungen.";
        }

        if (results.Select(run => string.Join(",", run.Runs.Select(result => result.Scenario).Distinct().Order(StringComparer.Ordinal))).Distinct().Count() > 1)
        {
            yield return "unterschiedliche Szenarien.";
        }

        if (results.SelectMany(run => run.Models.Where(model => model.Key != "judge").Select(model => model.Value)).Distinct().Count() > 1)
        {
            yield return "die Rollen verwenden unterschiedliche Modelle (Hauptvergleich: dasselbe Modell für alle Rollen).";
        }

        if (results.Select(run => run.Models.GetValueOrDefault("judge")).Distinct().Count() > 1)
        {
            yield return "unterschiedliche Judge-Modelle.";
        }
    }

    private static void PerVariant(StringBuilder text, IReadOnlyDictionary<string, EvalResults?> runs, IReadOnlyList<string> present)
    {
        if (present.Count == 0)
        {
            return;
        }

        var summaries = present.Select(variant => runs[variant]!.Summary).ToList();
        Line(text, $"## Pro Variante");
        text.AppendLine();
        Line(text, $"| Kennzahl | {string.Join(" | ", present)} |");
        Line(text, $"|---|{string.Concat(present.Select(_ => "---|"))}");
        Row(text, "Erfolg", summaries.Select(summary => F($"{summary.Passed}/{summary.Runs} ({summary.SuccessRate * 100:0} %)")));
        foreach (var type in CheckTypes.All.Where(type => summaries.Any(summary => summary.Checks.ContainsKey(type))))
        {
            Row(text, $"`{type}`", summaries.Select(summary => summary.Checks.TryGetValue(type, out var tally) ? Tally(tally) : "–"));
        }

        Row(text, "Faktentreue (Judge, Mittel)", summaries.Select(summary => summary.MeanFaithfulness is { } mean ? F($"{mean:0.00}") : "–"));
        Row(text, "Revisionsrunden pro Lauf", summaries.Select(summary => F($"{PerRun(summary.RevisionRounds, summary.Runs):0.00}")));
        Row(text, "LLM-Aufrufe pro Lauf", summaries.Select(summary => F($"{PerRun(summary.LlmCalls, summary.Runs):0.0}")));
        Row(text, "Tokens pro Lauf (ein/aus)", summaries.Select(summary => F($"{PerRun(summary.InputTokens, summary.Runs):0} / {PerRun(summary.OutputTokens, summary.Runs):0}")));
        Row(text, "Kosten pro Lauf", summaries.Select(summary => F($"{(summary.Runs == 0 ? 0 : summary.CostUsd / summary.Runs):0.000} USD")));
        Row(text, "Kosten gesamt", summaries.Select(summary => F($"{summary.CostUsd:0.00} USD")));
        Row(text, "Latenz p50 / p95", summaries.Select(summary => F($"{summary.LatencyP50Seconds:0.0} / {summary.LatencyP95Seconds:0.0} s")));
        Row(text, "Budgetabbrüche", summaries.Select(summary => F($"{summary.BudgetExceeded}")));
        Row(text, "`fixture_miss`", summaries.Select(summary => F($"{summary.FixtureMisses}")));
        Row(text, "Judge-Kosten (nicht in den Kosten)", summaries.Select(summary => F($"{summary.JudgeCostUsd:0.00} USD")));
        text.AppendLine();
        Line(text, $"Pro Lauf: über alle gezählten Läufe, auch die mit abgelehntem Intake. Prüfungen: bestanden/bewertet, dahinter die übersprungenen.");
        text.AppendLine();
    }

    private static void PerScenario(StringBuilder text, IReadOnlyDictionary<string, EvalResults?> runs, IReadOnlyList<string> present, IReadOnlyList<Scenario> scenarios)
    {
        if (present.Count == 0)
        {
            return;
        }

        Line(text, $"## Pro Szenario");
        text.AppendLine();
        Line(text, $"| Szenario | Merkmale | {string.Join(" | ", present)} |");
        Line(text, $"|---|---|{string.Concat(present.Select(_ => "---|"))}");
        foreach (var scenario in Ordered(runs, present, scenarios))
        {
            var tags = scenarios.FirstOrDefault(item => item.Id == scenario)?.Tags.Where(tag => tag != ScenarioSet.SmokeTag) ?? [];
            Line(text, $"| {scenario} | {string.Join(", ", tags)} | {string.Join(" | ", present.Select(variant => ScenarioCell(runs[variant]!, scenario)))} |");
        }

        text.AppendLine();
        Line(text, $"Zelle: bestanden/Läufe · Kosten · Latenz, bei Wiederholungen als Spannweite min–max; nicht bestandene Prüfungen in Klammern.");
        text.AppendLine();
    }

    private static void PerFeature(StringBuilder text, IReadOnlyDictionary<string, EvalResults?> runs, IReadOnlyList<string> present, IReadOnlyList<Scenario> scenarios)
    {
        var features = Features.Where(feature => scenarios.Any(scenario => scenario.Tagged(feature))).ToList();
        if (present.Count == 0 || features.Count == 0)
        {
            return;
        }

        Line(text, $"## Pro Merkmal");
        text.AppendLine();
        Line(text, $"| Merkmal | Szenarien | {string.Join(" | ", present)} |");
        Line(text, $"|---|---|{string.Concat(present.Select(_ => "---|"))}");
        foreach (var feature in features)
        {
            var ids = scenarios.Where(scenario => scenario.Tagged(feature)).Select(scenario => scenario.Id).ToHashSet(StringComparer.Ordinal);
            Line(text, $"| {feature} | {ids.Count} | {string.Join(" | ", present.Select(variant =>
            {
                var counted = runs[variant]!.Runs.Where(run => run.Counted && ids.Contains(run.Scenario)).ToList();
                return counted.Count == 0 ? "–" : F($"{counted.Count(run => run.Passed)}/{counted.Count}");
            }))} |");
        }

        text.AppendLine();
    }

    /// <summary>The scenarios in the order of the set, then any others the runs hold.</summary>
    private static IEnumerable<string> Ordered(IReadOnlyDictionary<string, EvalResults?> runs, IReadOnlyList<string> present, IReadOnlyList<Scenario> scenarios)
    {
        var ran = present.SelectMany(variant => runs[variant]!.Runs.Select(run => run.Scenario)).ToHashSet(StringComparer.Ordinal);
        return scenarios.Select(scenario => scenario.Id).Where(ran.Contains).Concat(ran.Where(id => scenarios.All(scenario => scenario.Id != id)).Order(StringComparer.Ordinal));
    }

    private static string ScenarioCell(EvalResults results, string scenario)
    {
        var all = results.Runs.Where(run => run.Scenario == scenario).ToList();
        if (all.Count == 0)
        {
            return "–";
        }

        var counted = all.Where(run => run.Counted).ToList();
        if (counted.Count == 0)
        {
            return "übersprungen";
        }

        var cell = F($"{counted.Count(run => run.Passed)}/{counted.Count}");
        if (counted.Any(run => run.Ran))
        {
            var ran = counted.Where(run => run.Ran).ToList();
            cell += $" · {Spread(ran.Select(run => (double)run.CostUsd), "0.00")} USD · {Spread(ran.Select(run => run.DurationSeconds), "0")} s";
        }

        var failed = counted.SelectMany(run => run.Checks).Where(check => check.Outcome == CheckOutcome.Failed).Select(check => check.Type).Distinct().ToList();
        return failed.Count == 0 ? cell : $"{cell} ({string.Join(", ", failed)})";
    }

    private static string Spread(IEnumerable<double> values, string format)
    {
        var list = values.ToList();
        var (min, max) = (list.Min(), list.Max());
        return min.ToString(format, CultureInfo.InvariantCulture) == max.ToString(format, CultureInfo.InvariantCulture)
            ? min.ToString(format, CultureInfo.InvariantCulture)
            : $"{min.ToString(format, CultureInfo.InvariantCulture)}–{max.ToString(format, CultureInfo.InvariantCulture)}";
    }

    private static string Tally(CheckTally tally)
    {
        var rated = tally.Passed + tally.Failed;
        var cell = rated == 0 ? "–" : F($"{tally.Passed}/{rated}");
        return tally.Skipped == 0 ? cell : F($"{cell} ({tally.Skipped} übersprungen)");
    }

    private static double PerRun(double total, int runs) => runs == 0 ? 0 : total / runs;

    private static void Row(StringBuilder text, string name, IEnumerable<string> cells) => text.Append("| ").Append(name).Append(" | ").Append(string.Join(" | ", cells)).AppendLine(" |");

    private static void Line(StringBuilder text, FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));

    private static string F(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal);
}
