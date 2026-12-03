using System.Diagnostics;

using ModelContextProtocol.Client;

namespace Weibel.Core.Mcp;

/// <summary>Outcome of connecting to one MCP server and listing its tools.</summary>
public sealed record McpCheckResult(
    McpServerDefinition Server,
    string? ServerName,
    string? ServerVersion,
    string? ProtocolVersion,
    IReadOnlyList<string> ToolNames,
    IReadOnlyList<string> MissingTools,
    TimeSpan Duration,
    string? Error)
{
    public bool IsOk => Error is null && MissingTools.Count == 0;
}

/// <summary>
/// Connects to an MCP server over Streamable HTTP, lists its tools and compares them with the expected ones.
/// Failures (unreachable, timeout, protocol errors) become a result with <see cref="McpCheckResult.Error"/>, never an exception.
/// </summary>
/// <param name="createHttpClient">Creates the HTTP client per server; tests pass the client of an in-process server.</param>
public sealed class McpServerCheck(Func<McpServerDefinition, HttpClient> createHttpClient)
{
    public McpServerCheck()
        : this(_ => new HttpClient())
    {
    }

    public async Task<McpCheckResult> RunAsync(McpServerDefinition server, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(server);

        var started = Stopwatch.GetTimestamp();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            var transport = new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = server.Endpoint,
                    Name = server.Id,
                    TransportMode = HttpTransportMode.StreamableHttp,
                    ConnectionTimeout = timeout,
                },
                createHttpClient(server),
                loggerFactory: null,
                ownsHttpClient: true);

            await using var client = await McpClient.CreateAsync(transport, cancellationToken: timeoutSource.Token);
            var tools = await client.ListToolsAsync(cancellationToken: timeoutSource.Token);

            IReadOnlyList<string> names = [.. tools.Select(tool => tool.Name)];
            IReadOnlyList<string> missing = [.. server.ExpectedTools.Except(names, StringComparer.Ordinal)];

            return new McpCheckResult(
                server,
                client.ServerInfo?.Name,
                client.ServerInfo?.Version,
                client.NegotiatedProtocolVersion,
                names,
                missing,
                Stopwatch.GetElapsedTime(started),
                Error: null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failed(server, started, $"keine Antwort innerhalb von {timeout.TotalSeconds:0} s");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Failed(server, started, Describe(exception));
        }
    }

    private static McpCheckResult Failed(McpServerDefinition server, long started, string error) =>
        new(server, null, null, null, [], [], Stopwatch.GetElapsedTime(started), error);

    private static string Describe(Exception exception)
    {
        var innermost = exception;
        while (innermost.InnerException is not null)
        {
            innermost = innermost.InnerException;
        }

        return innermost == exception || exception.Message.Contains(innermost.Message, StringComparison.Ordinal)
            ? exception.Message
            : $"{exception.Message} ({innermost.Message})";
    }
}
