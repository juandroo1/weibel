using System.Diagnostics;

using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;

namespace Weibel.Core.Llm;

/// <summary>Result of the model check of <c>weibel check</c>.</summary>
public sealed record ModelCheckResult(string Model, LlmBackend Backend, TimeSpan Duration, BudgetUsage? Usage, string? Answer, string? Error)
{
    public bool IsOk => Error is null;
}

/// <summary>Checks a model with one minimal call: backend reachable, signed in or key valid, model known.</summary>
public sealed class ModelCheck(Func<WeibelConfiguration, string, RunBudget, IChatClient> createChatClient)
{
    public const string Prompt = "Antworte nur mit OK.";

    public ModelCheck()
        : this((configuration, model, budget) => ChatClientFactory.Create(configuration, model, budget))
    {
    }

    public async Task<ModelCheckResult> RunAsync(WeibelConfiguration configuration, string model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // A budget of its own: one call, so the cost of the check is measured like in a run.
        var budget = new RunBudget(new BudgetOptions { MaxLlmCalls = 1, MaxCostUsd = 1m });
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var client = createChatClient(configuration, model, budget);
            var response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, Prompt)], new ChatOptions { MaxOutputTokens = 256 }, cancellationToken);
            return new ModelCheckResult(model, configuration.Llm.Kind, stopwatch.Elapsed, budget.Usage, response.Text.Trim(), null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new ModelCheckResult(model, configuration.Llm.Kind, stopwatch.Elapsed, budget.Usage, null, exception.Message);
        }
    }
}
