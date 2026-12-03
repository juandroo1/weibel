using System.Runtime.CompilerServices;

using Microsoft.Extensions.AI;

using Weibel.Core.Configuration;
using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Core.Budget;

/// <summary>
/// Enforces the run budget on every model turn (AK-8.2): refuses the call when a limit is reached, then books tokens
/// and cost: Claude Code's estimate on the subscription backend, otherwise tokens × price of the model.
/// </summary>
public sealed class BudgetChatClient(IChatClient inner, RunBudget budget, ModelPrices prices, string model) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        budget.BeginCall();
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        Book(response.Usage, response.AdditionalProperties, options?.ModelId);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        budget.BeginCall();
        var usage = new UsageDetails();
        AdditionalPropertiesDictionary? properties = null;
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            foreach (var content in update.Contents.OfType<UsageContent>())
            {
                usage.Add(content.Details);
            }

            if (update.AdditionalProperties?.ContainsKey(ClaudeCodeChatClient.CostProperty) == true)
            {
                properties = update.AdditionalProperties;
            }

            yield return update;
        }

        Book(usage, properties, options?.ModelId);
    }

    private void Book(UsageDetails? usage, AdditionalPropertiesDictionary? properties, string? modelOverride)
    {
        var estimated = properties?.TryGetValue(ClaudeCodeChatClient.CostProperty, out var value) == true && value is double;
        var cost = estimated ? (decimal)(double)properties![ClaudeCodeChatClient.CostProperty]! : prices.Cost(modelOverride ?? model, usage);
        budget.Record(usage?.InputTokenCount ?? 0, usage?.OutputTokenCount ?? 0, cost, estimated);
    }
}
