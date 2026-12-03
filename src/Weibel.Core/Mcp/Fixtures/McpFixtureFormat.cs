using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using ModelContextProtocol.Protocol;

namespace Weibel.Core.Mcp.Fixtures;

/// <summary>
/// Format of recorded MCP traffic (plan.md, section 3), written by the recorder and read by the replay mock:
/// <c>&lt;dir&gt;/&lt;server&gt;/server.json</c> (identity and tools/list) and <c>&lt;dir&gt;/&lt;server&gt;/calls.jsonl</c>
/// (one recorded tool call per line). Serialized with <c>McpJsonUtilities.DefaultOptions</c>.
/// </summary>
public static class McpFixtureFormat
{
    public const string ServerFileName = "server.json";
    public const string CallsFileName = "calls.jsonl";

    /// <summary>
    /// <c>_meta</c> key the mock sets on a result it has no recording for; the value says why. Weibel's MCP client
    /// reports it as <c>fixture_miss</c> and removes it, so the model sees the same as with the real server.
    /// </summary>
    public const string FixtureMissMetaKey = "weibel/fixture_miss";
}

/// <summary>Identity and tool list of an MCP server (<c>server.json</c>).</summary>
public sealed class McpServerSnapshot
{
    [JsonPropertyName("serverInfo")]
    public required Implementation ServerInfo { get; init; }

    [JsonPropertyName("instructions")]
    public string? Instructions { get; init; }

    [JsonPropertyName("tools")]
    public required IList<Tool> Tools { get; init; }
}

/// <summary>One tool call with its arguments and the unchanged result of the server (a line of <c>calls.jsonl</c>).</summary>
public sealed class RecordedCall
{
    [JsonPropertyName("tool")]
    public required string Tool { get; init; }

    [JsonPropertyName("arguments")]
    public required JsonObject Arguments { get; init; }

    [JsonPropertyName("result")]
    public required CallToolResult Result { get; init; }
}
