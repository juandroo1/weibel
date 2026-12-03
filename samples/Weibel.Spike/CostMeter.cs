using Microsoft.Extensions.AI;

using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Spike;

/// <summary>Counts LLM calls, tokens and cost under the agent's tool loop (each model turn passes through here).</summary>
internal sealed class CostMeter(IChatClient inner) : DelegatingChatClient(inner)
{
    // Sonnet 5.5 list prices in USD per million tokens (input, output); only for the API backend's estimate.
    private const double InputPrice = 2.0;
    private const double OutputPrice = 10.0;

    public int Calls { get; private set; }

    public long InputTokens { get; private set; }

    public long OutputTokens { get; private set; }

    public double CostUsd { get; private set; }

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        Calls++;
        InputTokens += response.Usage?.InputTokenCount ?? 0;
        OutputTokens += response.Usage?.OutputTokenCount ?? 0;
        CostUsd += response.AdditionalProperties?.TryGetValue(ClaudeCodeChatClient.CostProperty, out var cost) == true && cost is double value
            ? value
            : ((response.Usage?.InputTokenCount ?? 0) * InputPrice + (response.Usage?.OutputTokenCount ?? 0) * OutputPrice) / 1_000_000;
        return response;
    }

    public override string ToString() =>
        FormattableString.Invariant($"{Calls} LLM-Aufrufe · {InputTokens} Input-Tokens · {OutputTokens} Output-Tokens · ≈ {CostUsd:0.0000} USD");
}
