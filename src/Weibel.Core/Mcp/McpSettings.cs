namespace Weibel.Core.Mcp;

/// <summary>An MCP server Weibel depends on, with the tools it must offer (plan.md, section 3).</summary>
public sealed record McpServerDefinition(string Id, string DisplayName, Uri Endpoint, IReadOnlyList<string> ExpectedTools);

/// <summary>Endpoints, timeout and recording of the two MCP servers, from <c>WeibelConfiguration.McpSettings</c>.</summary>
/// <param name="RecordDirectory">WEIBEL_RECORD_DIR: record tools/list and every tool call as fixtures; null = off.</param>
public sealed record McpSettings(McpServerDefinition Parlament, McpServerDefinition Perron, TimeSpan Timeout, string? RecordDirectory = null)
{
    public static readonly IReadOnlyList<string> ParlamentTools = ["search_debates", "get_document", "get_business"];
    public static readonly IReadOnlyList<string> PerronTools = ["find_stops", "plan_trip", "get_departures"];

    public IReadOnlyList<McpServerDefinition> Servers => [Parlament, Perron];
}
