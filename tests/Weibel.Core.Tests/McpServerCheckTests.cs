using Weibel.Core.Mcp;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests;

/// <summary>Connection check against the replay mocks in-process; failures become results, not exceptions.</summary>
public class McpServerCheckTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static McpServerDefinition Definition(string id, params string[] expectedTools) =>
        new(id, id, new Uri("http://localhost/mcp"), expectedTools);

    [Fact]
    public async Task Reports_server_identity_protocol_and_tools()
    {
        await using var mock = new MockServer("parlament");
        var check = new McpServerCheck(_ => mock.CreateClient());

        var result = await check.RunAsync(Definition("parlament", [.. McpSettings.ParlamentTools]), Timeout, Token);

        Assert.True(result.IsOk, result.Error);
        Assert.Equal("frag-das-parlament", result.ServerName);
        Assert.False(string.IsNullOrEmpty(result.ProtocolVersion));
        Assert.Equal(McpSettings.ParlamentTools, result.ToolNames);
        Assert.Empty(result.MissingTools);
    }

    [Fact]
    public async Task Missing_expected_tools_fail_the_check()
    {
        await using var mock = new MockServer("perron");
        var check = new McpServerCheck(_ => mock.CreateClient());

        var result = await check.RunAsync(Definition("perron", "plan_trip", "get_journey"), Timeout, Token);

        Assert.False(result.IsOk);
        Assert.Null(result.Error);
        Assert.Equal(["get_journey"], result.MissingTools);
    }

    [Fact]
    public async Task Unreachable_server_becomes_an_error_result()
    {
        var check = new McpServerCheck();
        var unreachable = new McpServerDefinition("perron", "Perron", new Uri("http://127.0.0.1:1/mcp"), McpSettings.PerronTools);

        var result = await check.RunAsync(unreachable, Timeout, Token);

        Assert.False(result.IsOk);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Empty(result.ToolNames);
    }

    [Fact]
    public async Task Silent_server_becomes_a_timeout_result()
    {
        var check = new McpServerCheck(_ => new HttpClient(new SilentHandler()));

        var result = await check.RunAsync(Definition("parlament", "search_debates"), TimeSpan.FromMilliseconds(300), Token);

        Assert.False(result.IsOk);
        Assert.Equal("keine Antwort innerhalb von 0 s", result.Error);
    }

    private sealed class SilentHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }
}
