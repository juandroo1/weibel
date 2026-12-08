using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Hosting;
using Weibel.Workflow.Runs;

namespace Weibel.Browser.Tests;

/// <summary>
/// The web UI on Kestrel at <c>127.0.0.1</c> with a free port, for a real browser: fake models, the mocks of
/// <see cref="RunFixture"/> and its clock, so the appointment of the recorded set lies ahead (no cost, any date).
/// </summary>
internal sealed class WebUiServer : WebApplicationFactory<WebSettings>
{
    /// <summary>The reviewer always finds the same defect: the approval shows a marked sentence and asks before approving.</summary>
    public const string Defect = "Die Quelle nennt kein Datum.";

    private readonly RunFixture fixture;

    public WebUiServer(RunFixture fixture)
    {
        this.fixture = fixture;
        UseKestrel();
        StartServer();
        var addresses = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        BaseAddress = new Uri(addresses.Single());
    }

    public Uri BaseAddress { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        // The scripts of Blazor come from the static web assets of the build; outside Development only with this.
        builder.UseStaticWebAssets();
        builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        builder.UseSetting("WEIBEL_WEB_URLS", "http://127.0.0.1:0");
        foreach (var (name, value) in fixture.Variables())
        {
            builder.UseSetting(name, value);
        }

        var clock = new FixedTimeProvider(RunFixture.Now);
        var reviewer = new FakeChatClient(FakeChatClient.Text(JsonSerializer.Serialize(new { issues = new[] { new { sentence = "S1", problem = Defect, severity = "major" } } })));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton(new McpServerCheck(fixture.Http));
            services.AddSingleton(FakeModelReadiness.Ready());
            services.AddSingleton(new RunLauncher(fixture.Configuration(), clock, RunFixture.Backends(reviewer: reviewer), fixture.Http, RunSurface.Web));
        });
    }
}
