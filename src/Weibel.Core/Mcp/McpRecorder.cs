using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol;
using ModelContextProtocol.Protocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Core.Mcp;

/// <summary>
/// Writes the traffic of one MCP server as fixtures (WEIBEL_RECORD_DIR, plan.md, section 3): the tool list once,
/// every tool call appended as a line. Safe for parallel calls.
/// </summary>
public sealed class McpRecorder
{
    // Fixed line feed, so recordings are the same on every platform.
    private static readonly JsonSerializerOptions Indented = new(McpJsonUtilities.DefaultOptions) { WriteIndented = true, NewLine = "\n" };
    private static readonly JsonSerializerOptions Compact = new(McpJsonUtilities.DefaultOptions) { WriteIndented = false };

    private readonly SemaphoreSlim gate = new(1, 1);

    public McpRecorder(string recordDirectory, string serverId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recordDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(serverId);
        Directory = System.IO.Directory.CreateDirectory(Path.Combine(recordDirectory, serverId));
    }

    public DirectoryInfo Directory { get; }

    public Task WriteServerAsync(McpServerSnapshot snapshot, CancellationToken cancellationToken) =>
        File.WriteAllTextAsync(
            Path.Combine(Directory.FullName, McpFixtureFormat.ServerFileName),
            JsonSerializer.Serialize(snapshot, Indented) + "\n",
            cancellationToken);

    public async Task AppendCallAsync(string tool, JsonObject arguments, CallToolResult result, CancellationToken cancellationToken)
    {
        var line = JsonSerializer.Serialize(new RecordedCall { Tool = tool, Arguments = arguments, Result = result }, Compact) + "\n";
        await gate.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(Path.Combine(Directory.FullName, McpFixtureFormat.CallsFileName), line, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }
}
