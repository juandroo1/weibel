using Anthropic;

using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Llm.ClaudeCode;
using Weibel.Core.Telemetry;

namespace Weibel.Core.Llm;

/// <summary>
/// Creates the chat client for a model: the backend (API or subscription), a span per LLM call with tokens
/// (prompts only with WEIBEL_TRACE_SENSITIVE) and, for a run, the budget. Agents work the same on both backends.
/// </summary>
public static class ChatClientFactory
{
    public const int DefaultMaxOutputTokens = 16_000;

    /// <summary>The backend alone, without telemetry and budget.</summary>
    public static IChatClient CreateBackend(LlmOptions llm, string model)
    {
        ArgumentNullException.ThrowIfNull(llm);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        return llm.Kind switch
        {
            LlmBackend.Api => new AnthropicClient { ApiKey = llm.ApiKey }.AsIChatClient(model, DefaultMaxOutputTokens),
            LlmBackend.ClaudeCode => new ClaudeCodeChatClient(new ClaudeCodeOptions(model) { Executable = llm.ClaudeExecutable }),
            _ => throw new ArgumentOutOfRangeException(nameof(llm), llm.Kind, "Unknown backend."),
        };
    }

    /// <param name="budget">The run's budget; null for calls outside a run (e.g. <c>weibel check</c>).</param>
    /// <param name="backend">For tests: replaces the backend, e.g. with a fake chat client.</param>
    /// <param name="agent">The agent the client belongs to; its usage is booked per agent.</param>
    public static IChatClient Create(WeibelConfiguration configuration, string model, RunBudget? budget = null, IChatClient? backend = null, string? agent = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var builder = (backend ?? CreateBackend(configuration.Llm, model)).AsBuilder()
            // The model on every request: span name and gen_ai.request.model carry it on both backends.
            .ConfigureOptions(options => options.ModelId ??= model)
            .UseOpenTelemetry(sourceName: WeibelTelemetry.LlmSourceName, configure: client => client.EnableSensitiveData = configuration.Telemetry.TraceSensitive);
        if (budget is not null)
        {
            builder.Use(inner => new BudgetChatClient(inner, budget, configuration.Prices, model, agent));
        }

        return builder.Build();
    }
}
