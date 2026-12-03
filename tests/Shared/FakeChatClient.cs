using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.AI;

namespace Weibel.Tests.Shared;

/// <summary>
/// Chat client with fixed answers for tests (no LLM, no cost): returns the queued responses in order, the last one
/// again when the queue is empty, and records every request.
/// </summary>
internal sealed class FakeChatClient : IChatClient
{
    private readonly ConcurrentQueue<ChatResponse> responses;
    private readonly ConcurrentQueue<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> requests = new();
    private ChatResponse last;

    public FakeChatClient(params ChatResponse[] responses)
    {
        ArgumentOutOfRangeException.ThrowIfZero(responses.Length);
        this.responses = new(responses);
        last = responses[^1];
    }

    /// <summary>A text answer with token usage, optionally with Claude Code's cost estimate.</summary>
    public static ChatResponse Text(string text, long inputTokens = 100, long outputTokens = 10, double? claudeCodeCost = null)
    {
        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
        {
            Usage = new UsageDetails { InputTokenCount = inputTokens, OutputTokenCount = outputTokens, TotalTokenCount = inputTokens + outputTokens },
            ModelId = "fake",
        };
        if (claudeCodeCost is { } cost)
        {
            response.AdditionalProperties = new() { [Weibel.Core.Llm.ClaudeCode.ClaudeCodeChatClient.CostProperty] = cost };
        }

        return response;
    }

    /// <summary>A tool call the agent's function-invocation loop runs.</summary>
    public static ChatResponse ToolCall(string name, IDictionary<string, object?>? arguments = null, string callId = "call-1") =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(callId, name, arguments)]))
        {
            Usage = new UsageDetails { InputTokenCount = 100, OutputTokenCount = 10, TotalTokenCount = 110 },
        };

    /// <summary>Thrown instead of answering, e.g. to simulate a missing CLI.</summary>
    public Exception? Failure { get; init; }

    public IReadOnlyList<(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)> Requests => [.. requests];

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        requests.Enqueue(([.. messages], options));
        await Task.Yield();
        if (Failure is not null)
        {
            throw Failure;
        }

        if (responses.TryDequeue(out var response))
        {
            last = response;
        }

        return last;
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }
}
