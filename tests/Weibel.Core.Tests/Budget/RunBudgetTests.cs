using Weibel.Core.Budget;
using Weibel.Core.Configuration;

namespace Weibel.Core.Tests.Budget;

/// <summary>The budget continues across processes (AK-6.3, AK-8.2).</summary>
public class RunBudgetTests
{
    [Fact]
    public void Restored_usage_counts_against_the_limits()
    {
        var budget = new RunBudget(new BudgetOptions { MaxLlmCalls = 7, MaxCostUsd = 1.50m });

        budget.Restore(new BudgetUsage(6, 1000, 100, 0.40m, true));
        budget.BeginCall();

        Assert.Equal(new BudgetUsage(7, 1000, 100, 0.40m, true), budget.Usage);
        var exception = Assert.Throws<BudgetExceededException>(budget.BeginCall);
        Assert.StartsWith("Budget erreicht: 7 von höchstens 7 LLM-Aufrufen", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_is_only_for_a_fresh_budget()
    {
        var budget = new RunBudget(new BudgetOptions());
        budget.BeginCall();

        Assert.Throws<InvalidOperationException>(() => budget.Restore(new BudgetUsage(1, 0, 0, 0m, false)));
    }
}
