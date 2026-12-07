using System.Text.Json;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Weibel.Core.Mcp;

namespace Weibel.Web.Health;

/// <summary>
/// <c>/health</c> (AK-5.5): Healthy when the web UI runs and both MCP servers answer with their tools; Degraded
/// (still HTTP 200) when one is missing, since a run can go on without one (AK-8.3 of spec 001). No model call.
/// </summary>
public static class HealthEndpoint
{
    public const string Path = "/health";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static IHealthChecksBuilder AddMcpChecks(this IHealthChecksBuilder builder) =>
        builder
            .AddCheck<McpHealthCheck<Parlament>>("parlament")
            .AddCheck<McpHealthCheck<Perron>>("perron");

    public static IEndpointConventionBuilder MapWeibelHealth(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks(Path, new HealthCheckOptions
        {
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                var body = new
                {
                    status = report.Status.ToString(),
                    servers = report.Entries.Select(entry => new { name = entry.Key, status = entry.Value.Status.ToString(), description = entry.Value.Description }),
                };
                await context.Response.WriteAsync(JsonSerializer.Serialize(body, Json));
            },
        });

    /// <summary>Markers for the two servers, so that each check has its own type.</summary>
    public sealed class Parlament;

    public sealed class Perron;

    private sealed class McpHealthCheck<TServer>(McpStatus status) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            var results = await status.GetAsync(cancellationToken);
            var result = typeof(TServer) == typeof(Parlament) ? results[0] : results[1];
            return result.IsOk ? HealthCheckResult.Healthy(Describe(result)) : HealthCheckResult.Degraded(Describe(result));
        }

        private static string Describe(McpCheckResult result) =>
            result.Error is not null ? $"{result.Server.DisplayName} nicht erreichbar: {result.Error}"
            : result.MissingTools.Count > 0 ? $"{result.Server.DisplayName}: Tools fehlen ({string.Join(", ", result.MissingTools)})"
            : $"{result.Server.DisplayName} erreichbar, {result.ToolNames.Count} Tools";
    }
}
