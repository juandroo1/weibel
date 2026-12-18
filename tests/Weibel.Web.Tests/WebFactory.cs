using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Hosting;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>The web UI in-process against both mocks of <see cref="RunFixture"/>, with its temporary data directory; by default in the mode local.</summary>
internal sealed class WebFactory(RunFixture fixture, params (string Name, string? Value)[] more) : WebApplicationFactory<WebSettings>
{
    /// <summary>Readiness of the language model; by default ready without the real CLI.</summary>
    public LlmReadiness? Model { get; init; }

    /// <summary>What Anthropic answers to the check of a key; by default nothing leaves the test (no network, no cost).</summary>
    public HttpMessageHandler? Anthropic { get; init; }

    /// <summary>The models of the briefings; by default the fakes of <see cref="RunFixture"/>.</summary>
    public AgentBackends? Backends { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        // Without sign-in as in spec 003 (AK-7.1 of spec 004); tests of accounts pass WEIBEL_WEB_AUTH=accounts.
        builder.UseSetting(WebAuth.Variable, "local");
        foreach (var (name, value) in fixture.Variables(more))
        {
            builder.UseSetting(name, value);
        }

        // Never the configured backend in tests: fake models and the mocks (no cost).
        builder.ConfigureTestServices(services => services
            .AddHttpClient(ApiKeyCheck.ClientName).ConfigurePrimaryHttpMessageHandler(() => Anthropic ?? new FakeAnthropic((Func<HttpRequestMessage, HttpResponseMessage>)(_ => throw new HttpRequestException("Tests erreichen Anthropic nie."))))
            .Services
            .AddSingleton(new McpServerCheck(fixture.Http))
            .AddSingleton(Model ?? FakeModelReadiness.Ready())
            .AddSingleton(new RunLauncher(fixture.Configuration(more), TimeProvider.System, Backends ?? RunFixture.Backends(), fixture.Http, RunSurface.Web)));
    }
}
