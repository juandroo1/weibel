using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using ModelContextProtocol.Client;

using Weibel.Mocks;

namespace Weibel.Tests.Shared;

/// <summary>A replay mock MCP server in-process, reading the fixtures copied to the test output (or another directory).</summary>
internal sealed class MockServer(string server, string? fixturesDirectory = null) : WebApplicationFactory<Program>
{
    public static string FixturesDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "fixtures");

    public string Name { get; } = server;

    /// <summary>The MCP endpoint of a fixture set, or <c>/mcp</c> without recordings.</summary>
    public Uri Endpoint(string? set = null) => new(Server.BaseAddress, set is null ? "/mcp" : $"/mcp/{set}");

    public async Task<McpClient> ConnectAsync(string? set, CancellationToken cancellationToken)
    {
        var http = CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = Endpoint(set), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            null,
            true);
        return await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(MockFixture.ServerVariable, Name);
        builder.UseSetting(MockFixture.FixturesDirectoryVariable, fixturesDirectory ?? FixturesDirectory);
    }
}
