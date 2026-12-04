using System.Globalization;
using System.Text;

using Weibel.Core.Configuration;
using Weibel.Evals.Scenarios;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Results;

/// <summary>An estimated scenario run: cost per run and where the number comes from.</summary>
public sealed record CostLine(string Scenario, string Basis, decimal CostPerRunUsd, int Runs);

/// <summary>
/// <c>--dry-run</c> (AK-10.3): estimates the cost without any LLM call, from the mean cost of each scenario in the
/// previous eval run of the same series, otherwise from flat rates measured in live runs.
/// </summary>
public sealed record CostEstimate(IReadOnlyList<CostLine> Lines, decimal TotalUsd, decimal UpperBoundUsd)
{
    public const string FromPrevious = "letzter Lauf";
    public const string Flat = "Pauschale";
    public const string NoLlm = "ohne LLM";
    public const string NotRun = "übersprungen";

    /// <summary>Flat rate per run and variant, in USD (live runs on «Ausbau Bahninfrastruktur», 0.59 USD for the workflow).</summary>
    public static decimal FlatRate(RunVariant variant) => variant switch
    {
        RunVariant.WorkflowNoReviewer => 0.65m,
        RunVariant.SingleAgent => 0.60m,
        _ => 0.80m,
    };

    public const decimal PerRejection = 0.40m;

    /// <summary>Flat rate of one verdict of the judge (Opus), on top of the run; the judge has a budget of its own.</summary>
    public const decimal PerJudgement = 0.25m;
    public const decimal WithoutResearch = 0.10m;

    public static CostEstimate Create(
        IReadOnlyList<Scenario> scenarios, RunVariant variant, EvalMode mode, int repeat, EvalResults? previous, BudgetOptions budget)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(budget);
        var lines = new List<CostLine>();
        foreach (var scenario in scenarios)
        {
            if (mode == EvalMode.Live && scenario.RecordedOnly)
            {
                lines.Add(new CostLine(scenario.Id, NotRun, 0, 0));
            }
            else if (scenario.Has(CheckTypes.IntakeRejected))
            {
                lines.Add(new CostLine(scenario.Id, NoLlm, 0, repeat));
            }
            else if (previous?.Runs.Where(run => run.Scenario == scenario.Id && run.Ran).ToList() is { Count: > 0 } earlier)
            {
                var judge = !scenario.Has(CheckTypes.Judge) ? 0
                    : earlier.Any(run => run.Judge is not null) ? earlier.Where(run => run.Judge is not null).Average(run => run.Judge!.Usage.CostUsd)
                    : PerJudgement;
                lines.Add(new CostLine(scenario.Id, FromPrevious, Math.Round(earlier.Average(run => run.CostUsd) + judge, 2), repeat));
            }
            else
            {
                var rejections = scenario.ApprovalPolicy.Count(step => !step.Approves);
                var cost = scenario.Tagged("ausfall") && scenario.Fixtures?.StartsWith("parlament-", StringComparison.Ordinal) == true
                    ? WithoutResearch
                    : FlatRate(variant) + (rejections * PerRejection);
                lines.Add(new CostLine(scenario.Id, Flat, Math.Min(cost, budget.MaxCostUsd) + (scenario.Has(CheckTypes.Judge) ? PerJudgement : 0), repeat));
            }
        }

        var total = lines.Sum(line => line.CostPerRunUsd * line.Runs);
        var withLlm = lines.Where(line => line.Basis is FromPrevious or Flat).Sum(line => line.Runs);
        var judged = lines.Where(line => line.Basis is FromPrevious or Flat && scenarios.First(scenario => scenario.Id == line.Scenario).Has(CheckTypes.Judge)).Sum(line => line.Runs);
        return new CostEstimate(lines, total, (withLlm + judged) * budget.MaxCostUsd);
    }

    public string Render()
    {
        var text = new StringBuilder();
        foreach (var line in Lines)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{line.Scenario,-12} {line.Basis,-14} {line.CostPerRunUsd,6:0.00} USD × {line.Runs}"));
        }

        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Geschätzt: {TotalUsd:0.00} USD mit Judge · höchstens {UpperBoundUsd:0.00} USD (Budget pro Lauf und pro Urteil). Kein LLM-Aufruf."));
        return text.ToString().ReplaceLineEndings("\n");
    }
}
