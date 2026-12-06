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
    public void Every_booked_call_is_reported_with_the_usage_so_far()
    {
        var budget = new RunBudget(new BudgetOptions());
        var reported = new List<BudgetUsage>();
        budget.OnRecorded = reported.Add;

        budget.BeginCall();
        budget.Record(100, 10, 0.01m, false, "research", TimeSpan.FromSeconds(2));
        budget.BeginCall();
        budget.Record(50, 5, 0.02m, true, "author", TimeSpan.FromSeconds(3));

        Assert.Equal([new BudgetUsage(1, 100, 10, 0.01m, false), new BudgetUsage(2, 150, 15, 0.03m, true)], reported);
    }

    [Fact]
    public void Restore_is_only_for_a_fresh_budget()
    {
        var budget = new RunBudget(new BudgetOptions());
        budget.BeginCall();

        Assert.Throws<InvalidOperationException>(() => budget.Restore(new BudgetUsage(1, 0, 0, 0m, false)));
    }

    [Fact]
    public void Usage_is_booked_per_agent_and_restored_with_it()
    {
        var budget = new RunBudget(new BudgetOptions());
        budget.BeginCall();
        budget.Record(100, 10, 0.01m, false, "research", TimeSpan.FromSeconds(2));
        budget.BeginCall();
        budget.Record(50, 5, 0.02m, false, "author", TimeSpan.FromSeconds(3));
        budget.BeginCall();
        budget.Record(100, 10, 0.01m, false, "research", TimeSpan.FromSeconds(1));

        Assert.Equal([new AgentUsage("research", 2, 200, 20, 0.02m, 3), new AgentUsage("author", 1, 50, 5, 0.02m, 3)], budget.Agents);
        Assert.Equal(new BudgetUsage(3, 250, 25, 0.04m, false), budget.Usage);

        var restored = new RunBudget(new BudgetOptions());
        restored.Restore(budget.Usage, budget.Agents);
        Assert.Equal(budget.Agents, restored.Agents);
    }
}
