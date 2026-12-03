using Microsoft.Extensions.AI;

using Weibel.Core.Mcp;

namespace Weibel.Core.Tests;

/// <summary>A server counts as down when it was called and every call failed (AK-8.3).</summary>
public class McpCallMonitorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_a_server_whose_every_call_failed_is_down()
    {
        var monitor = new McpCallMonitor();
        var failing = (AIFunction)monitor.Watch([AIFunctionFactory.Create(string () => throw new TimeoutException("zu langsam"), "search")])[0];
        var working = (AIFunction)monitor.Watch([AIFunctionFactory.Create(() => "Fehler: unbekannte Nummer", "get_business")])[0];

        Assert.False(monitor.AllFailed);
        await Assert.ThrowsAsync<TimeoutException>(() => failing.InvokeAsync(cancellationToken: Token).AsTask());
        Assert.Equal((true, "zu langsam"), (monitor.AllFailed, monitor.LastError));

        // An error result of the tool is an answer of the server.
        await working.InvokeAsync(cancellationToken: Token);
        Assert.Equal((1, 1, false), (monitor.Succeeded, monitor.Failed, monitor.AllFailed));
    }

    [Fact]
    public async Task A_cancelled_run_is_not_an_outage()
    {
        var monitor = new McpCallMonitor();
        using var cancel = new CancellationTokenSource();
        var tool = (AIFunction)monitor.Watch([AIFunctionFactory.Create(async (CancellationToken token) => { await cancel.CancelAsync(); token.ThrowIfCancellationRequested(); return "nie"; }, "search")])[0];

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tool.InvokeAsync(cancellationToken: cancel.Token).AsTask());

        Assert.Equal(0, monitor.Failed);
    }
}
