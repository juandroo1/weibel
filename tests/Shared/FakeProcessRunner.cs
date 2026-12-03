using System.Text.Json.Nodes;

using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Tests.Shared;

/// <summary>Stands in for the Claude Code CLI: returns prepared replies in order and records every call.</summary>
internal sealed class FakeProcessRunner : IProcessRunner
{
    private readonly Queue<ProcessResult> replies = new();

    public List<ProcessSpec> Calls { get; } = [];

    /// <summary>The system prompt file is deleted after each call, so its content is captured here.</summary>
    public List<string> SystemPrompts { get; } = [];

    public FakeProcessRunner Reply(ProcessResult result)
    {
        replies.Enqueue(result);
        return this;
    }

    /// <summary>A successful <c>claude -p --output-format json</c> result.</summary>
    public FakeProcessRunner ReplyStructured(JsonNode? structuredOutput, string? result = null, string stopReason = "end_turn") =>
        Reply(new ProcessResult(0, Result(structuredOutput, result, stopReason).ToJsonString(), ""));

    public FakeProcessRunner ReplyToolCalls(params (string Name, string ArgumentsJson)[] calls) =>
        ReplyStructured(new JsonObject
        {
            ["tool_calls"] = new JsonArray([.. calls.Select(call => (JsonNode)new JsonObject { ["name"] = call.Name, ["arguments_json"] = call.ArgumentsJson })]),
            ["answer"] = null,
        }, stopReason: "tool_use");

    public FakeProcessRunner ReplyAnswer(JsonNode answer) =>
        ReplyStructured(new JsonObject { ["tool_calls"] = new JsonArray(), ["answer"] = answer });

    public static JsonObject Result(JsonNode? structuredOutput, string? result = null, string stopReason = "end_turn") => new()
    {
        ["type"] = "result",
        ["is_error"] = false,
        ["stop_reason"] = stopReason,
        ["result"] = result ?? "",
        ["structured_output"] = structuredOutput,
        ["total_cost_usd"] = 0.0125,
        ["modelUsage"] = new JsonObject
        {
            ["claude-sonnet-5-5"] = new JsonObject
            {
                ["inputTokens"] = 4,
                ["outputTokens"] = 163,
                ["cacheReadInputTokens"] = 1463,
                ["cacheCreationInputTokens"] = 1551,
            },
        },
    };

    public Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        Calls.Add(spec);
        var systemFile = spec.Arguments[spec.Arguments.ToList().IndexOf("--system-prompt-file") + 1];
        SystemPrompts.Add(File.ReadAllText(systemFile));
        if (replies.Count == 0)
        {
            throw new InvalidOperationException("No prepared reply left.");
        }

        return Task.FromResult(replies.Dequeue());
    }
}
