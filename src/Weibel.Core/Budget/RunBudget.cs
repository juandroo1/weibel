using System.Globalization;

using Weibel.Core.Configuration;

namespace Weibel.Core.Budget;

/// <summary>The run hit its budget (AK-8.2); the CLI ends with exit code 3.</summary>
public sealed class BudgetExceededException(string message) : Exception(message);

/// <summary>What a run has used so far.</summary>
public sealed record BudgetUsage(int LlmCalls, long InputTokens, long OutputTokens, decimal CostUsd, bool CostEstimated);

/// <summary>Usage of one agent in a run (run-report.json, AK-7.1); <see cref="LlmSeconds"/> is the time spent in model calls.</summary>
public sealed record AgentUsage(string Agent, int LlmCalls, long InputTokens, long OutputTokens, decimal CostUsd, double LlmSeconds);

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
    private readonly Dictionary<string, AgentUsage> agents = new(StringComparer.Ordinal);

    public BudgetOptions Limits { get; } = limits ?? throw new ArgumentNullException(nameof(limits));

    /// <summary>Called after every booked call with the usage so far (progress of a run); outside the lock.</summary>
    public Action<BudgetUsage>? OnRecorded { get; set; }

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

    /// <summary>Usage per agent, in the order of their first call; calls outside an agent count as «other».</summary>
    public IReadOnlyList<AgentUsage> Agents
    {
        get
        {
            lock (gate)
            {
                return [.. agents.Values];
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
    public void Restore(BudgetUsage usage, IReadOnlyList<AgentUsage>? perAgent = null)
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
            agents.Clear();
            foreach (var agent in perAgent ?? [])
            {
                agents[agent.Agent] = agent;
            }
        }
    }

    /// <summary>Books the usage of a finished call.</summary>
    /// <param name="costEstimated">True on the subscription backend: the cost is Claude Code's estimate.</param>
    public void Record(long input, long output, decimal callCost, bool costEstimated) => Record(input, output, callCost, costEstimated, null, TimeSpan.Zero);

    /// <summary>Books the usage of a finished call of <paramref name="agent"/> (null: outside an agent).</summary>
    public void Record(long input, long output, decimal callCost, bool costEstimated, string? agent, TimeSpan duration)
    {
        Book(input, output, callCost, costEstimated, agent, duration);
        OnRecorded?.Invoke(Usage);
    }

    private void Book(long input, long output, decimal callCost, bool costEstimated, string? agent, TimeSpan duration)
    {
        lock (gate)
        {
            inputTokens += input;
            outputTokens += output;
            cost += callCost;
            estimated |= costEstimated;
            var name = agent ?? "other";
            var known = agents.TryGetValue(name, out var found) ? found : new AgentUsage(name, 0, 0, 0, 0m, 0);
            agents[name] = known with
            {
                LlmCalls = known.LlmCalls + 1,
                InputTokens = known.InputTokens + input,
                OutputTokens = known.OutputTokens + output,
                CostUsd = known.CostUsd + callCost,
                LlmSeconds = known.LlmSeconds + duration.TotalSeconds,
            };
        }
    }
}
