using System.Diagnostics;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Mcp;

/// <summary>
/// Counts the tool calls of one MCP server in one run (AK-8.3). The server counts as failed when it was called and
/// every call failed (timeout, HTTP error); a tool that answers with an error result does not count as failed.
/// Thread-safe.
/// </summary>
public sealed class McpCallMonitor
{
    private int succeeded;
    private int failed;
    private volatile string? lastError;

    public int Succeeded => Volatile.Read(ref succeeded);

    public int Failed => Volatile.Read(ref failed);

    /// <summary>Called at least once, and no call succeeded.</summary>
    public bool AllFailed => Failed > 0 && Succeeded == 0;

    /// <summary>Message of the last failed call.</summary>
    public string? LastError => lastError;

    /// <summary>The tools, each wrapped so its calls are counted.</summary>
    public IReadOnlyList<AITool> Watch(IEnumerable<AITool> tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        return [.. tools.Select(tool => tool is AIFunction function ? new MonitoredTool(function, this) : tool)];
    }

    private sealed class MonitoredTool(AIFunction inner, McpCallMonitor monitor) : DelegatingAIFunction(inner)
    {
        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            try
            {
                var result = await base.InvokeCoreAsync(arguments, cancellationToken);
                Interlocked.Increment(ref monitor.succeeded);
                return result;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                Interlocked.Increment(ref monitor.failed);
                monitor.lastError = exception.Message;
                Activity.Current?.AddEvent(new ActivityEvent("mcp_call_failed", tags: new ActivityTagsCollection { ["weibel.tool"] = Name }));
                throw;
            }
        }
    }
}
