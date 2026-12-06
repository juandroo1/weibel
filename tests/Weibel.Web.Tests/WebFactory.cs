using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Mcp;
using Weibel.Tests.Shared;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>The web UI in-process against both mocks of <see cref="RunFixture"/>, with its temporary data directory.</summary>
internal sealed class WebFactory(RunFixture fixture, params (string Name, string? Value)[] more) : WebApplicationFactory<WebSettings>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        foreach (var (name, value) in fixture.Variables(more))
        {
            builder.UseSetting(name, value);
        }

        builder.ConfigureTestServices(services => services.AddSingleton(new McpServerCheck(fixture.Http)));
    }
}
