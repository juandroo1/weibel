using Anthropic;

using Microsoft.Extensions.AI;

using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Core.Llm;

/// <summary>Creates the chat client for a model on the configured backend; agents work the same on both.</summary>
public static class ChatClientFactory
{
    public const int DefaultMaxOutputTokens = 16_000;

    public static IChatClient Create(LlmSettings settings, string model)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);

        return settings.Backend switch
        {
            LlmBackend.Api => new AnthropicClient { ApiKey = settings.ApiKey }.AsIChatClient(model, DefaultMaxOutputTokens),
            LlmBackend.ClaudeCode => new ClaudeCodeChatClient(new ClaudeCodeOptions(model) { Executable = settings.ClaudeExecutable }),
            _ => throw new ArgumentOutOfRangeException(nameof(settings), settings.Backend, "Unknown backend."),
        };
    }
}
