using System.Globalization;

using Weibel.Core.Configuration;

namespace Weibel.Core.Budget;

/// <summary>The run hit its budget (AK-8.2); the CLI ends with exit code 3.</summary>
public sealed class BudgetExceededException(string message) : Exception(message);

/// <summary>What a run has used so far.</summary>
public sealed record BudgetUsage(int LlmCalls, long InputTokens, long OutputTokens, decimal CostUsd, bool CostEstimated);

/// <summary>
/// Budget of one run (AK-8.2): number of LLM calls and cost, shared by all agents of the run, also in parallel branches.
/// A call is refused when a limit is already reached; the last call can therefore exceed the cost limit by its own cost.
/// </summary>
public sealed class RunBudget(BudgetOptions limits)
{
    private readonly Lock gate = new();
    private int calls;
    private long inputTokens;
    private long outputTokens;
    private decimal cost;
    private bool estimated;

    public BudgetOptions Limits { get; } = limits ?? throw new ArgumentNullException(nameof(limits));

    public BudgetUsage Usage
    {
        get
        {
            lock (gate)
            {
                return new BudgetUsage(calls, inputTokens, outputTokens, cost, estimated);
            }
        }
    }

    /// <summary>Reserves the next call.</summary>
    /// <exception cref="BudgetExceededException">The number of calls or the cost limit is reached.</exception>
    public void BeginCall()
    {
        lock (gate)
        {
            if (calls >= Limits.MaxLlmCalls)
            {
                throw new BudgetExceededException(
                    $"Budget erreicht: {calls} von höchstens {Limits.MaxLlmCalls} LLM-Aufrufen (WEIBEL_BUDGET_MAX_LLM_CALLS).");
            }

            if (cost >= Limits.MaxCostUsd)
            {
                throw new BudgetExceededException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Budget erreicht: {cost:0.0000} USD von höchstens {Limits.MaxCostUsd:0.00} USD (WEIBEL_BUDGET_MAX_COST_USD)."));
            }

            calls++;
        }
    }

    /// <summary>
    /// Continues the run's usage from a checkpoint (AK-6.3): the budget applies to the whole run, also across
    /// processes. Only for a fresh budget, before the first call.
    /// </summary>
    public void Restore(BudgetUsage usage)
    {
        ArgumentNullException.ThrowIfNull(usage);
        lock (gate)
        {
            if (calls > 0)
            {
                throw new InvalidOperationException("Das Budget wurde in diesem Prozess schon verwendet.");
            }

            calls = usage.LlmCalls;
            inputTokens = usage.InputTokens;
            outputTokens = usage.OutputTokens;
            cost = usage.CostUsd;
            estimated = usage.CostEstimated;
        }
    }

    /// <summary>Books the usage of a finished call.</summary>
    /// <param name="costEstimated">True on the subscription backend: the cost is Claude Code's estimate.</param>
    public void Record(long input, long output, decimal callCost, bool costEstimated)
    {
        lock (gate)
        {
            inputTokens += input;
            outputTokens += output;
            cost += callCost;
            estimated |= costEstimated;
        }
    }
}
