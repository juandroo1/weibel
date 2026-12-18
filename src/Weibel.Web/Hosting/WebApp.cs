using OpenTelemetry.Trace;

using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;
using Weibel.Web.Accounts;
using Weibel.Web.Components;
using Weibel.Web.Health;
using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Hosting;

/// <summary>Services and request pipeline of the web UI; Program only adds the start and its errors.</summary>
public static class WebApp
{
    public const string ServiceName = "weibel-web";

    public static WebApplicationBuilder AddWeibelWeb(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        LocalDefaults.Apply(builder.Configuration, builder.Configuration, builder.Environment.ContentRootPath);
        var services = builder.Services;

        // Only the console, filtered: no API key in a log (spec 004, AK-3.5; decision log, task 1.1).
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options => options.FormatterName = RedactingConsoleFormatter.FormatterName)
            .AddConsoleFormatter<RedactingConsoleFormatter, Microsoft.Extensions.Logging.Console.ConsoleFormatterOptions>();

        // Loaded on first use, after the host has its final configuration (tests override it); Program asks for it
        // right after Build, so an invalid configuration stops the start with one line per setting.
        services.AddSingleton(provider => WebSettings.Load(provider.GetRequiredService<IConfiguration>(), LoopbackGuard.InContainer(provider.GetRequiredService<IConfiguration>())));
        services.AddSingleton(provider => new RunStore(provider.GetRequiredService<WebSettings>().Weibel.Data.DataDirectory));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new McpServerCheck());
        services.AddSingleton<McpStatus>();

        // Readiness of the language model without a model call (spec 003, AK-6.1).
        services.AddSingleton(provider => new LlmReadiness(
            provider.GetRequiredService<WebSettings>().Weibel.Llm, LoopbackGuard.InContainer(provider.GetRequiredService<IConfiguration>())));
        services.AddSingleton<LlmStatus>();

        // Runs of the web UI (plan.md of spec 002, section 4): one launcher for the configured backend, one
        // coordinator that also cancels the active runs on shutdown.
        services.AddSingleton(provider => new RunLauncher(provider.GetRequiredService<WebSettings>().Weibel, provider.GetRequiredService<TimeProvider>(), surface: RunSurface.Web));
        services.AddSingleton<RunCoordinator>();
        services.AddHostedService(provider => provider.GetRequiredService<RunCoordinator>());
        services.AddSingleton<RunOverview>();

        // Accounts (spec 004): identity, cookie and fallback policy only in the mode accounts; local stays as in
        // spec 003. The mode is read here to register the services and again, validated, in WebSettings.
        var accounts = WebAuth.Of(builder.Configuration) == WebAuthMode.Accounts;
        if (accounts)
        {
            services.AddWeibelAccounts();
        }

        // The key ring in the data directory: with accounts it protects the stored API keys; in the container the
        // default folder would be lost with the container. Locally without accounts the user profile stays.
        if (accounts || LoopbackGuard.InContainer(builder.Configuration))
        {
            services.AddWeibelKeyRing();
        }

        services.AddHealthChecks().AddMcpChecks();
        services.AddRazorComponents().AddInteractiveServerComponents();

        // Spans of page requests and downloads next to those of the runs (plan.md, section 2); not /health, not
        // the SignalR connection of Blazor and not static files.
        services.AddOpenTelemetry().WithTracing(tracing => WeibelTelemetry
            .Configure(tracing, builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"], ServiceName)
            .AddAspNetCoreInstrumentation(options => options.Filter = context => IsTraced(context.Request.Path))
            .SetSampler(new WebSampler()));
        return builder;
    }

    public static WebApplication UseWeibelWeb(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
        }

        app.UseSecurityHeaders();
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        var accounts = app.Services.GetRequiredService<WebSettings>().Auth == WebAuthMode.Accounts;
        if (accounts)
        {
            app.UseAuthentication();
            app.UseRateLimiter();
            app.UsePasswordFirst();
            app.UseAuthorization();
        }

        app.UseAntiforgery();

        // Without sign-in: /health (no data of persons), styles, fonts and scripts; everything else needs an account.
        app.MapWeibelHealth().AllowAnonymous();
        app.MapRunFiles();
        app.MapStaticAssets().AllowAnonymous();
        if (accounts)
        {
            app.MapSignOut();
        }

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = "'none'");
        return app;
    }

    /// <summary>Requests that get a span: pages and downloads.</summary>
    public static bool IsTraced(PathString path) =>
        !path.StartsWithSegments(HealthEndpoint.Path, StringComparison.OrdinalIgnoreCase)
        && !path.StartsWithSegments("/_blazor", StringComparison.OrdinalIgnoreCase)
        && !path.StartsWithSegments("/_framework", StringComparison.OrdinalIgnoreCase)
        && (path.StartsWithSegments("/runs", StringComparison.OrdinalIgnoreCase) || !System.IO.Path.HasExtension(path.Value));
}
