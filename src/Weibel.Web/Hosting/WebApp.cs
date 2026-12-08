using Microsoft.AspNetCore.DataProtection;

using OpenTelemetry.Trace;

using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;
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

        // In the container the default key folder is lost with the container; keep the keys of antiforgery and
        // the circuits in the volume of the runs. Locally the default folder in the user profile stays.
        if (LoopbackGuard.InContainer(builder.Configuration))
        {
            var data = builder.Configuration["WEIBEL_DATA_DIR"] is { Length: > 0 } directory ? directory : "data";
            services.AddDataProtection().SetApplicationName("weibel-web").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(data, "keys")));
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
        app.UseAntiforgery();

        app.MapWeibelHealth();
        app.MapRunFiles();
        app.MapStaticAssets();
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
