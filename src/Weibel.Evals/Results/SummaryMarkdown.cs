using System.Globalization;
using System.Text;

using Weibel.Evals.Scenarios;

namespace Weibel.Evals.Results;

/// <summary><c>summary.md</c>: one table per eval run, with the comparison to the previous run (AK-10.2).</summary>
public static class SummaryMarkdown
{
    public static string Render(EvalResults results)
    {
        ArgumentNullException.ThrowIfNull(results);
        var summary = results.Summary;
        var text = new StringBuilder();
        Line(text, $"# Eval {results.Id}: {results.Suite}, {results.Mode}, {results.Variant}");
        text.AppendLine();
        Line(text, $"Backend {results.Backend} · Modelle {string.Join(", ", results.Models.Select(model => $"{model.Key} {model.Value}"))} · Budget {results.BudgetMaxCostUsd:0.00} USD und {results.BudgetMaxLlmCalls} Aufrufe pro Lauf · {results.Repeat} Wiederholung(en)");
        text.AppendLine();
        Line(text, $"**Bestanden:** {summary.Passed} von {summary.Runs} ({summary.SuccessRate:P0}) · **Kosten:** {summary.CostUsd:0.00} USD · **LLM-Aufrufe:** {summary.LlmCalls} · **Tokens:** {summary.InputTokens} ein, {summary.OutputTokens} aus · **Latenz:** p50 {summary.LatencyP50Seconds:0.0} s, p95 {summary.LatencyP95Seconds:0.0} s · **Revisionsrunden:** {summary.RevisionRounds} · **fixture_miss:** {summary.FixtureMisses} · **Budgetabbrüche:** {summary.BudgetExceeded}");
        text.AppendLine();
        if (summary.Judged > 0)
        {
            Line(text, $"**Judge ({string.Join(", ", results.Models.Where(model => model.Key == "judge").Select(model => model.Value))}):** mittlere Faktentreue {summary.MeanFaithfulness:0.00} über {summary.Judged} Läufe · {summary.JudgeLlmCalls} Aufrufe · {summary.JudgeCostUsd:0.00} USD (nicht in den Kosten der Läufe)");
            text.AppendLine();
        }

        var types = CheckTypes.All.Where(summary.Checks.ContainsKey).ToList();
        text.AppendLine("| Prüfung | bestanden | nicht bestanden | übersprungen |");
        text.AppendLine("|---|---|---|---|");
        foreach (var type in types)
        {
            var tally = summary.Checks[type];
            Line(text, $"| `{type}` | {tally.Passed} | {tally.Failed} | {tally.Skipped} |");
        }

        text.AppendLine();
        text.AppendLine("| Szenario | Status | Ergebnis | Aufrufe | Kosten (USD) | Zeit (s) | Revisionen | fixture_miss | Hinweis |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var run in results.Runs)
        {
            var name = results.Repeat > 1 ? $"{run.Scenario} #{run.Repetition}" : run.Scenario;
            var verdict = !run.Counted ? "–" : run.Passed ? "✓" : "✗";
            var notes = run.Checks.Where(check => check.Outcome == CheckOutcome.Failed).Select(check => $"{check.Type}: {check.Detail}").ToList();
            if (!run.Passed && !string.IsNullOrWhiteSpace(run.Message))
            {
                notes.Insert(0, run.Message!);
            }

            Line(text, $"| {name} | {run.Status} | {verdict} | {run.LlmCalls} | {run.CostUsd:0.00} | {run.DurationSeconds:0.0} | {run.RevisionRounds} | {run.FixtureMisses} | {Cell(string.Join("; ", notes))} |");
        }

        if (results.Repeat > 1)
        {
            text.AppendLine();
            text.AppendLine("| Szenario | bestanden | Kosten (USD) | Zeit (s) |");
            text.AppendLine("|---|---|---|---|");
            foreach (var scenario in summary.Scenarios)
            {
                Line(text, $"| {scenario.Scenario} | {scenario.Passed}/{scenario.Runs} | {scenario.CostMinUsd:0.00}–{scenario.CostMaxUsd:0.00} | {scenario.DurationMinSeconds:0.0}–{scenario.DurationMaxSeconds:0.0} |");
            }
        }

        text.AppendLine();
        if (results.Comparison is { } comparison)
        {
            Line(text, $"## Vergleich mit {comparison.Previous}");
            text.AppendLine();
            Line(text, $"Erfolgsquote {Signed(comparison.SuccessRateDelta * 100, "0")} Prozentpunkte · Kosten pro Lauf {Signed((double)comparison.CostPerRunDeltaUsd, "0.00")} USD · LLM-Aufrufe pro Lauf {Signed(comparison.LlmCallsPerRunDelta, "0.0")} · Latenz p50 {Signed(comparison.LatencyP50DeltaSeconds, "0.0")} s{(comparison.MeanFaithfulnessDelta is { } delta ? $" · Faktentreue {Signed(delta, "0.00")}" : "")}");
            text.AppendLine();
            if (comparison.Changes.Count == 0)
            {
                text.AppendLine("Kein Szenario besser oder schlechter.");
            }
            else
            {
                foreach (var change in comparison.Changes)
                {
                    Line(text, $"- {change.Scenario}: {change.Change} ({change.Before} → {change.After})");
                }
            }
        }
        else
        {
            text.AppendLine("Erster Lauf dieser Suite, dieses Modus und dieser Variante: kein Vergleich.");
        }

        return text.ToString().ReplaceLineEndings("\n");
    }

    private static void Line(StringBuilder text, FormattableString line) => text.AppendLine(line.ToString(CultureInfo.InvariantCulture));

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");

    private static string Signed(double value, string format) =>
        (value > 0 ? "+" : "") + value.ToString(format, CultureInfo.InvariantCulture);
}
