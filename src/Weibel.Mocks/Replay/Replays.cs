using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol.Protocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Mocks.Replay;

/// <summary>Answers tool calls from the recordings of a fixture set (plan.md, section 3, «Zuordnung»).</summary>
public interface IReplay
{
    /// <param name="empty">Behaviour <c>empty</c>: the server's empty result, without fixture_miss.</param>
    CallToolResult Call(string tool, JsonObject arguments, bool empty);
}

public static class Replays
{
    /// <param name="ownCalls">How many of the calls (at the start) belong to the set itself rather than to its base.</param>
    public static IReplay For(string server, IReadOnlyList<RecordedCall> calls, int ownCalls = 0) => server switch
    {
        "parlament" => new ParlamentReplay(calls, ownCalls),
        "perron" => new PerronReplay(calls),
        _ => throw new ArgumentOutOfRangeException(nameof(server), server, "Unknown server."),
    };

    /// <summary>Marks a result as fixture_miss; Weibel's MCP client reports and removes the marker.</summary>
    public static CallToolResult Miss(CallToolResult result, string reason)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.Meta ??= [];
        result.Meta[McpFixtureFormat.FixtureMissMetaKey] = reason;
        return result;
    }

    public static CallToolResult Text(string text, bool isError = false) =>
        new() { Content = [new TextContentBlock { Text = text }], IsError = isError ? true : null };

    /// <summary>Structured result as the Parlament-RAG server sends it: structuredContent plus the same as JSON text.</summary>
    public static CallToolResult Structured(JsonObject content) =>
        new() { StructuredContent = JsonSerializer.SerializeToElement(content), Content = [new TextContentBlock { Text = content.ToJsonString() }] };

    /// <summary>The structured content as a mutable object, or null.</summary>
    public static JsonObject? StructuredOf(CallToolResult result) =>
        result?.StructuredContent is { ValueKind: JsonValueKind.Object } element ? JsonNode.Parse(element.GetRawText())!.AsObject() : null;

    /// <summary>A copy, so later changes (e.g. the miss marker) never touch the loaded recording.</summary>
    public static CallToolResult Copy(CallToolResult result) => new()
    {
        Content = result.Content,
        StructuredContent = result.StructuredContent?.Clone(),
        IsError = result.IsError,
        Meta = result.Meta?.DeepClone().AsObject(),
    };
}
