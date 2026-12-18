using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Hosting;
using Weibel.Web.Tests;
using Weibel.Workflow.Runs;

namespace Weibel.Browser.Tests;

/// <summary>
/// The web UI on Kestrel at <c>127.0.0.1</c> with a free port, for a real browser: fake models, the mocks of
/// <see cref="RunFixture"/> and its clock, so the appointment of the recorded set lies ahead (no cost, any date).
/// </summary>
/// <param name="ModelReady">The language model is ready; otherwise the CLI is missing, as in the container image.</param>
/// <param name="ParlamentDown">The server of the parliament data does not answer.</param>
/// <param name="AuthorHangs">The author never answers: a started briefing stays in progress.</param>
/// <param name="Accounts">With accounts (spec 004): sign-in, database in the data folder, a fake Anthropic for keys.</param>
internal sealed record WebUiOptions(bool ModelReady = true, bool ParlamentDown = false, bool AuthorHangs = false, bool Accounts = false);

internal sealed class WebUiServer : WebApplicationFactory<WebSettings>
{
    /// <summary>The reviewer always finds the same defect: the approval shows a marked sentence and asks before approving.</summary>
    public const string Defect = "Die Quelle nennt kein Datum.";

    private readonly RunFixture fixture;
    private readonly WebUiOptions options;

    public WebUiServer(RunFixture fixture, WebUiOptions? options = null)
    {
        this.fixture = fixture;
        this.options = options ?? new WebUiOptions();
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
        // Without sign-in as in spec 003 (AK-7.1 of spec 004).
        builder.UseSetting(WebAuth.Variable, options.Accounts ? "accounts" : "local");
        foreach (var (name, value) in fixture.Variables())
        {
            builder.UseSetting(name, value);
        }

        var clock = new FixedTimeProvider(RunFixture.Now);
        var reviewer = new FakeChatClient(FakeChatClient.Text(JsonSerializer.Serialize(new { issues = new[] { new { sentence = "S1", problem = Defect, severity = "major" } } })));
        builder.ConfigureTestServices(services =>
        {
            // The check of a key never leaves the test: Anthropic accepts the test key with all three models.
            services.AddHttpClient(ApiKeyCheck.ClientName).ConfigurePrimaryHttpMessageHandler(() => FakeAnthropic.Accepting());
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            // A server that does not answer: a client whose every request fails, as with a stopped container.
            services.AddSingleton(new McpServerCheck(server => options.ParlamentDown && server.Id == "parlament"
                ? new HttpClient(new Unreachable())
                : fixture.Http(server)));
            services.AddSingleton(options.ModelReady ? FakeModelReadiness.Ready() : FakeModelReadiness.MissingInContainer());
            var backends = RunFixture.Backends(reviewer: reviewer);
            services.AddSingleton(new RunLauncher(
                fixture.Configuration(), clock, options.AuthorHangs ? backends with { Author = new Hanging() } : backends, fixture.Http, RunSurface.Web));
        });
    }

    private sealed class Unreachable : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("Verbindung abgelehnt (127.0.0.1:8000)"));
    }

    /// <summary>Answers only when cancelled: the briefing stays at «Briefing schreiben».</summary>
    private sealed class Hanging : IChatClient
    {
        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new OperationCanceledException(cancellationToken);
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            yield break;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
