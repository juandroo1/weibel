using Weibel.Core.Mcp;
using Weibel.Web.Hosting;

namespace Weibel.Web.Health;

/// <summary>
/// Reachability of both MCP servers, as <c>weibel check --no-model</c> (connection and tool list, no model), kept
/// for 30 seconds so that pages and the health endpoint do not hit the servers on every request.
/// </summary>
public sealed class McpStatus(WebSettings settings, McpServerCheck check, TimeProvider clock)
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    /// <summary>A health probe should answer quickly; the run itself keeps the configured timeout.</summary>
    private static readonly TimeSpan MaxTimeout = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim gate = new(1, 1);
    private (DateTimeOffset At, IReadOnlyList<McpCheckResult> Results)? cached;

    /// <summary>One line for a server: reachable with its tools, unreachable with the reason, or tools missing.</summary>
    public static string Describe(McpCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Error is not null ? $"{result.Server.DisplayName} nicht erreichbar: {result.Error}"
            : result.MissingTools.Count > 0 ? $"{result.Server.DisplayName}: Tools fehlen ({string.Join(", ", result.MissingTools)})"
            : $"{result.Server.DisplayName} erreichbar, {result.ToolNames.Count} Tools";
    }

    public async Task<IReadOnlyList<McpCheckResult>> GetAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cached is { } entry && clock.GetUtcNow() - entry.At < CacheDuration)
            {
                return entry.Results;
            }

            var mcp = settings.Weibel.McpSettings;
            var timeout = mcp.Timeout < MaxTimeout ? mcp.Timeout : MaxTimeout;
            IReadOnlyList<McpCheckResult> results = await Task.WhenAll(
                check.RunAsync(mcp.Parlament, timeout, cancellationToken),
                check.RunAsync(mcp.Perron, timeout, cancellationToken));
            cached = (clock.GetUtcNow(), results);
            return results;
        }
        finally
        {
            gate.Release();
        }
    }
}
