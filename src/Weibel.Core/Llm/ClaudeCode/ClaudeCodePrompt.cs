using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Llm.ClaudeCode;

/// <summary>
/// Turns a chat request into one stateless <c>claude -p</c> call: a system prompt (instructions plus the tool protocol),
/// the conversation as text on stdin, and a JSON schema for the reply.
/// Claude Code runs without its own tools; a tool call is part of the structured reply and is executed by Weibel
/// (allowlist, recording, spans), exactly as with the API backend.
/// </summary>
internal static class ClaudeCodePrompt
{
    public const string ToolCallsProperty = "tool_calls";
    public const string AnswerProperty = "answer";

    // Compact JSON on one line (the default options of Microsoft.Extensions.AI indent).
    private static readonly JsonSerializerOptions CompactJson = new(AIJsonUtilities.DefaultOptions) { WriteIndented = false };

    public static string System(IEnumerable<ChatMessage> messages, ChatOptions? options, IReadOnlyList<AIFunctionDeclaration> tools)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(options?.Instructions))
        {
            parts.Add(options.Instructions.Trim());
        }

        parts.AddRange(messages.Where(message => message.Role == ChatRole.System).Select(message => message.Text.Trim()).Where(text => text.Length > 0));

        if (tools.Count > 0)
        {
            parts.Add(ToolProtocol(tools));
        }

        return string.Join("\n\n", parts);
    }

    /// <summary>The conversation without system messages; a single user message is passed unchanged.</summary>
    public static string Conversation(IReadOnlyList<ChatMessage> messages)
    {
        var turns = messages.Where(message => message.Role != ChatRole.System).ToList();
        if (turns.Count == 1 && turns[0].Role == ChatRole.User && turns[0].Contents.All(content => content is TextContent))
        {
            return turns[0].Text;
        }

        var builder = new StringBuilder("<conversation>\n");
        foreach (var message in turns)
        {
            var text = message.Text.Trim();
            if (text.Length > 0)
            {
                builder.Append(CultureInvariant($"[{message.Role.Value}]\n{text}\n\n"));
            }

            foreach (var call in message.Contents.OfType<FunctionCallContent>())
            {
                var arguments = JsonSerializer.Serialize(call.Arguments ?? new Dictionary<string, object?>(), CompactJson);
                builder.Append(CultureInvariant($"[tool call {call.CallId}] {call.Name} {arguments}\n\n"));
            }

            foreach (var result in message.Contents.OfType<FunctionResultContent>())
            {
                builder.Append(CultureInvariant($"<tool_result call_id=\"{result.CallId}\">\n{ResultText(result)}\n</tool_result>\n\n"));
            }
        }

        builder.Append("</conversation>\n\nReply to the last message of the conversation.");
        return builder.ToString();
    }

    /// <summary>Schema of the reply: the tool protocol with tools, the requested format without, or none for plain text.</summary>
    public static JsonObject? ReplySchema(IReadOnlyList<AIFunctionDeclaration> tools, JsonElement? answerSchema)
    {
        var answer = answerSchema is { } schema ? WithoutMetaSchema(schema) : null;
        if (tools.Count == 0)
        {
            return answer;
        }

        var names = new JsonArray([.. tools.Select(tool => (JsonNode)JsonValue.Create(tool.Name))]);
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                [ToolCallsProperty] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "Tools to call now; empty when the answer is final.",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["name"] = new JsonObject { ["type"] = "string", ["enum"] = names },
                            ["arguments_json"] = new JsonObject
                            {
                                ["type"] = "string",
                                ["description"] = "The arguments as a JSON object, encoded as a string; must match the input schema of the tool.",
                            },
                        },
                        ["required"] = new JsonArray("name", "arguments_json"),
                        ["additionalProperties"] = false,
                    },
                },
                [AnswerProperty] = new JsonObject
                {
                    ["description"] = "The final answer; null while tools are called.",
                    ["anyOf"] = new JsonArray(answer ?? new JsonObject { ["type"] = "string" }, new JsonObject { ["type"] = "null" }),
                },
            },
            ["required"] = new JsonArray(ToolCallsProperty, AnswerProperty),
            ["additionalProperties"] = false,
        };
    }

    private static string ToolProtocol(IReadOnlyList<AIFunctionDeclaration> tools)
    {
        var builder = new StringBuilder();
        builder.Append("""
            # Functions

            The functions below are executed by the application, not by you: you cannot call them as tools, and calling
            a tool with one of their names fails. Your only tool submits your structured reply. To use a function, put
            the request into that reply:
            - "tool_calls": the functions to execute now, each with "name" and "arguments_json" (a JSON object encoded
              as a string that matches the function's input schema); "answer": null. Independent requests can go into
              one reply. The results arrive in the next message as <tool_result> blocks.
            - When you are done: an empty "tool_calls" list and the final answer in "answer".
            Only the functions below exist.

            """);
        foreach (var tool in tools)
        {
            builder.Append(CultureInvariant($"\n## {tool.Name}\n{tool.Description}\nInput schema: {tool.JsonSchema.GetRawText()}\n"));
        }

        return builder.ToString().TrimEnd();
    }

    private static string ResultText(FunctionResultContent result) => result.Result switch
    {
        null => result.Exception?.Message ?? "",
        string text => text,
        JsonElement element => element.ValueKind == JsonValueKind.String ? element.GetString()! : element.GetRawText(),
        var other => JsonSerializer.Serialize(other, CompactJson),
    };

    /// <summary>
    /// The answer schema without <c>$schema</c> and with local <c>$ref</c>s inlined: the schema is embedded in the
    /// reply schema, where a pointer like <c>#/properties/recommended/properties/legs</c> (MEAI's form for a type used
    /// twice) no longer resolves, and Claude Code's strict mode rejects the <c>items: {}</c> next to it.
    /// </summary>
    private static JsonObject WithoutMetaSchema(JsonElement schema)
    {
        var root = JsonNode.Parse(schema.GetRawText())?.AsObject() ?? [];
        root.Remove("$schema");
        return (JsonObject)Inline(root, root, depth: 0);
    }

    private static JsonNode Inline(JsonNode node, JsonObject root, int depth)
    {
        switch (node)
        {
            case JsonObject value when value["$ref"]?.GetValue<string>() is { } reference && Resolve(root, reference) is { } target && depth < 32:
                var inlined = (JsonObject)Inline(target.DeepClone(), root, depth + 1);
                if (value["description"] is { } description)
                {
                    inlined["description"] = description.DeepClone();
                }

                return inlined;
            case JsonObject value:
                var copy = new JsonObject();
                foreach (var (key, child) in value)
                {
                    copy[key] = child is null ? null : Inline(child, root, depth);
                }

                return copy;
            case JsonArray array:
                return new JsonArray([.. array.Select(child => child is null ? null : Inline(child, root, depth))]);
            default:
                return node.DeepClone();
        }
    }

    /// <summary>A JSON pointer within the schema ("#", "#/properties/x/items"), or null.</summary>
    private static JsonNode? Resolve(JsonObject root, string reference)
    {
        if (!reference.StartsWith('#'))
        {
            return null;
        }

        JsonNode? current = root;
        foreach (var segment in reference[1..].Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = segment.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
            current = current switch
            {
                JsonObject value => value[name],
                JsonArray array when int.TryParse(name, CultureInfo.InvariantCulture, out var index) && index < array.Count => array[index],
                _ => null,
            };
        }

        return current;
    }

    private static string CultureInvariant(FormattableString text) => FormattableString.Invariant(text);
}
