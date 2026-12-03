using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Llm.ClaudeCode;

/// <summary>
/// <see cref="IChatClient"/> over the Claude Code CLI with the user's Claude subscription (<c>claude -p</c>).
/// Only for own, local use: the CLI is called unchanged, without its tools, CLAUDE.md, MCP servers, hooks or plugins,
/// and without the variables that would route the call to the API key or to a calling Claude Code session.
/// </summary>
public sealed class ClaudeCodeChatClient(ClaudeCodeOptions options, IProcessRunner? runner = null) : IChatClient
{
    public const string CostProperty = "claude_code_cost_usd";
    private const int ErrorExcerptLength = 300;

    // Variables that would route the call away from the subscription (an API key always wins in print mode),
    // override effort, or tie the call to a calling Claude Code session.
    // Same list as Parlament-RAG (llm/claude_code_client.py); other CLAUDE_CODE_* variables such as the Git Bash path stay.
    private static readonly string[] StrippedPrefixes = ["ANTHROPIC_", "CLAUDE_CODE_SESSION", "CLAUDE_CODE_MESSAGING"];

    private static readonly HashSet<string> StrippedVariables = new(StringComparer.OrdinalIgnoreCase)
    {
        "CLAUDE_CODE_EFFORT_LEVEL",
        "CLAUDE_CODE_OAUTH_TOKEN",
        "CLAUDE_CODE_USE_BEDROCK",
        "CLAUDE_CODE_USE_VERTEX",
        "CLAUDE_CODE_USE_FOUNDRY",
        "CLAUDE_CODE_CHILD_SESSION",
        "CLAUDE_CODE_ENTRYPOINT",
        "CLAUDE_CODE_EXECPATH",
        "CLAUDE_CODE_SSE_PORT",
        "CLAUDECODE",
        "CLAUDE_EFFORT",
        "CLAUDE_PID",
    };

    private readonly IProcessRunner runner = runner ?? new SystemProcessRunner();

    public ClaudeCodeOptions Options { get; } = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var history = messages.ToList();
        IReadOnlyList<AIFunctionDeclaration> tools = [.. options?.Tools?.OfType<AIFunctionDeclaration>() ?? []];
        var answerSchema = (options?.ResponseFormat as ChatResponseFormatJson)?.Schema;
        var replySchema = ClaudeCodePrompt.ReplySchema(tools, answerSchema);
        var model = options?.ModelId ?? Options.Model;

        var workingDirectory = Directory.CreateTempSubdirectory("weibel-claude-");
        try
        {
            var systemFile = Path.Combine(workingDirectory.FullName, "system.md");
            await File.WriteAllTextAsync(systemFile, ClaudeCodePrompt.System(history, options, tools), cancellationToken);

            var spec = new ProcessSpec(Options.Executable, Arguments(model, systemFile, replySchema), ClaudeCodePrompt.Conversation(history), workingDirectory.FullName, Environment());

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Options.Timeout);
            ProcessResult result;
            try
            {
                result = await runner.RunAsync(spec, timeout.Token);
            }
            catch (FileNotFoundException exception)
            {
                throw new ClaudeCodeException(
                    $"Claude Code CLI ('{Options.Executable}') nicht gefunden. Das Abo-Backend läuft nur lokal; sonst WEIBEL_LLM_BACKEND=api mit API-Key.", exception);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ClaudeCodeException($"Claude Code hat nach {Options.Timeout.TotalSeconds:0} s nicht geantwortet.", exception);
            }

            return ToResponse(result, tools, replySchema is not null);
        }
        finally
        {
            workingDirectory.Delete(recursive: true);
        }
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // The CLI is called once per turn; the complete reply is returned as updates.
        var response = await GetResponseAsync(messages, options, cancellationToken);
        foreach (var update in response.ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType?.IsInstanceOfType(this) == true ? this
        : serviceType == typeof(ChatClientMetadata) ? new ChatClientMetadata("claude-code", null, Options.Model)
        : null;

    public void Dispose()
    {
    }

    /// <summary>Environment for the CLI without the variables that bypass the subscription.</summary>
    public static IReadOnlyDictionary<string, string> Environment(System.Collections.IDictionary? source = null) =>
        (source ?? System.Environment.GetEnvironmentVariables())
            .Cast<System.Collections.DictionaryEntry>()
            .Select(entry => (Key: (string)entry.Key, Value: entry.Value as string ?? ""))
            .Where(entry => !StrippedVariables.Contains(entry.Key)
                && !StrippedPrefixes.Any(prefix => entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);

    private List<string> Arguments(string model, string systemFile, JsonObject? replySchema)
    {
        List<string> arguments =
        [
            "-p",
            "--output-format", "json",
            "--model", model,
            "--tools", "",
            "--safe-mode",
            "--no-session-persistence",
            "--strict-mcp-config",
            "--system-prompt-file", systemFile,
        ];
        if (Options.Effort is { } effort)
        {
            arguments.AddRange(["--effort", effort]);
        }

        if (replySchema is not null)
        {
            arguments.AddRange(["--json-schema", replySchema.ToJsonString()]);
        }

        return arguments;
    }

    private ChatResponse ToResponse(ProcessResult result, IReadOnlyList<AIFunctionDeclaration> tools, bool structured)
    {
        JsonObject data;
        try
        {
            data = JsonNode.Parse(result.Stdout)?.AsObject() ?? throw new JsonException("empty");
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new ClaudeCodeException($"Claude Code beendet mit Code {result.ExitCode}: {Excerpt(result.Stderr, result.Stdout)}", exception);
        }

        if (data["is_error"]?.GetValue<bool>() == true || result.ExitCode != 0)
        {
            throw new ClaudeCodeException(
                $"Claude Code meldet einen Fehler: {Excerpt(data["result"]?.ToString(), result.Stderr)} (angemeldet? `claude auth status`)");
        }

        var (model, usage) = Usage(data);
        var response = new ChatResponse { ModelId = model, Usage = usage, AdditionalProperties = [] };
        if (data["total_cost_usd"] is JsonValue cost && cost.TryGetValue(out double costUsd))
        {
            response.AdditionalProperties[CostProperty] = costUsd;
        }

        if (data["stop_reason"]?.ToString() == "refusal")
        {
            response.Messages.Add(new ChatMessage(ChatRole.Assistant, data["result"]?.ToString() ?? ""));
            response.FinishReason = ChatFinishReason.ContentFilter;
            return response;
        }

        if (!structured)
        {
            response.Messages.Add(new ChatMessage(ChatRole.Assistant, data["result"]?.ToString() ?? ""));
            response.FinishReason = ChatFinishReason.Stop;
            return response;
        }

        var output = data["structured_output"] ?? throw new ClaudeCodeException("Claude Code hat keine strukturierte Ausgabe geliefert.");
        if (tools.Count == 0)
        {
            response.Messages.Add(new ChatMessage(ChatRole.Assistant, output.ToJsonString()));
            response.FinishReason = ChatFinishReason.Stop;
            return response;
        }

        var calls = output[ClaudeCodePrompt.ToolCallsProperty]?.AsArray() ?? [];
        if (calls.Count > 0)
        {
            response.Messages.Add(new ChatMessage(ChatRole.Assistant, [.. calls.Select(call => ToFunctionCall(call!))]));
            response.FinishReason = ChatFinishReason.ToolCalls;
            return response;
        }

        var answer = output[ClaudeCodePrompt.AnswerProperty];
        var text = answer is JsonValue value && value.TryGetValue(out string? plain) ? plain : answer?.ToJsonString() ?? "";
        response.Messages.Add(new ChatMessage(ChatRole.Assistant, text));
        response.FinishReason = ChatFinishReason.Stop;
        return response;
    }

    private static FunctionCallContent ToFunctionCall(JsonNode call)
    {
        var name = call["name"]?.ToString() ?? "";
        var callId = $"call_{Guid.NewGuid():N}"[..17];
        var argumentsJson = call["arguments_json"]?.ToString() ?? "{}";
        try
        {
            var arguments = JsonSerializer.Deserialize<Dictionary<string, object?>>(argumentsJson, AIJsonUtilities.DefaultOptions)
                ?? throw new JsonException("arguments_json is null");
            return new FunctionCallContent(callId, name, arguments);
        }
        catch (JsonException exception)
        {
            return new FunctionCallContent(callId, name) { Exception = exception };
        }
    }

    /// <summary>Tokens summed over all models Claude Code used; the model is the one with the most output.</summary>
    private (string? Model, UsageDetails Usage) Usage(JsonObject data)
    {
        var perModel = data["modelUsage"]?.AsObject() ?? [];
        long Sum(string field) => perModel.Sum(entry => entry.Value?[field]?.GetValue<long>() ?? 0);

        var model = perModel.Count == 0 ? Options.Model
            : perModel.OrderByDescending(entry => entry.Value?["outputTokens"]?.GetValue<long>() ?? 0).First().Key;
        var input = Sum("inputTokens") + Sum("cacheReadInputTokens") + Sum("cacheCreationInputTokens");
        var output = Sum("outputTokens");

        return (model, new UsageDetails
        {
            InputTokenCount = input,
            OutputTokenCount = output,
            TotalTokenCount = input + output,
            CachedInputTokenCount = Sum("cacheReadInputTokens"),
        });
    }

    private static string Excerpt(params string?[] candidates)
    {
        var text = candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate))?.Trim() ?? "keine Ausgabe";
        return text.Length <= ErrorExcerptLength ? text : text[..ErrorExcerptLength] + "…";
    }
}
