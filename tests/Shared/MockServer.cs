using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Weibel.Mocks;

namespace Weibel.Tests.Shared;

/// <summary>A replay mock MCP server in-process, reading the fixtures copied to the test output.</summary>
internal sealed class MockServer(string server) : WebApplicationFactory<Program>
{
    public static string FixturesDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "fixtures");

    public string Name { get; } = server;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(MockFixture.ServerVariable, Name);
        builder.UseSetting(MockFixture.FixturesDirectoryVariable, FixturesDirectory);
    }
}
