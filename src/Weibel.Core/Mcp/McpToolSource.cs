using Microsoft.Extensions.AI;

using ModelContextProtocol.Client;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Core.Mcp;

/// <summary>
/// Connection to one MCP server and its tools, wrapped as <see cref="WeibelMcpTool"/>. Agents get a selection
/// (<see cref="Select"/>): the allowlist is enforced by filtering the tool list (plan.md, decision log).
/// </summary>
public sealed class McpToolSource : IAsyncDisposable
{
    private readonly McpClient client;

    private McpToolSource(McpClient client, McpServerDefinition server, IReadOnlyList<WeibelMcpTool> tools)
    {
        this.client = client;
        Server = server;
        Tools = tools;
    }

    public McpServerDefinition Server { get; }

    public IReadOnlyList<WeibelMcpTool> Tools { get; }

    /// <param name="recordDirectory">WEIBEL_RECORD_DIR: when set, tools/list and every call are written as fixtures.</param>
    /// <param name="httpClient">For tests; owned by the source.</param>
    public static async Task<McpToolSource> ConnectAsync(
        McpServerDefinition server, TimeSpan timeout, string? recordDirectory, HttpClient? httpClient = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(server);

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = server.Endpoint, TransportMode = HttpTransportMode.StreamableHttp, ConnectionTimeout = timeout },
            httpClient ?? new HttpClient(),
            null,
            true);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var client = await McpClient.CreateAsync(transport, cancellationToken: deadline.Token);
        try
        {
            var listed = await client.ListToolsAsync(cancellationToken: deadline.Token);
            McpRecorder? recorder = null;
            if (!string.IsNullOrWhiteSpace(recordDirectory))
            {
                recorder = new McpRecorder(recordDirectory, server.Id);
                await recorder.WriteServerAsync(
                    new McpServerSnapshot
                    {
                        ServerInfo = client.ServerInfo ?? throw new InvalidOperationException("Server ohne serverInfo."),
                        Instructions = client.ServerInstructions,
                        Tools = [.. listed.Select(tool => tool.ProtocolTool)],
                    },
                    cancellationToken);
            }

            return new McpToolSource(client, server, [.. listed.Select(tool => new WeibelMcpTool(tool, server, timeout, recorder))]);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    /// <summary>The allowed tools of an agent; every name must exist on the server.</summary>
    /// <exception cref="InvalidOperationException">A tool is missing on the server.</exception>
    public IReadOnlyList<AITool> Select(params IReadOnlyCollection<string> allowlist)
    {
        ArgumentNullException.ThrowIfNull(allowlist);
        var missing = allowlist.Except(Tools.Select(tool => tool.Name), StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"{Server.DisplayName} bietet {string.Join(", ", missing)} nicht an.");
        }

        return [.. Tools.Where(tool => allowlist.Contains(tool.Name, StringComparer.Ordinal))];
    }

    public ValueTask DisposeAsync() => client.DisposeAsync();
}
