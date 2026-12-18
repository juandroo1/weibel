using System.Text.Json;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Weibel.Core.Mcp;
using Weibel.Web.Hosting;

namespace Weibel.Web.Health;

/// <summary>
/// <c>/health</c> (AK-5.5 of spec 002, AK-6.3 of spec 003): Healthy when the web UI runs, both MCP servers answer
/// with their tools and the language model is ready; Degraded (still HTTP 200) when one of them is missing, since a
/// run can go on without one server (AK-8.3 of spec 001) and the form says what to do. No model call.
/// </summary>
public static class HealthEndpoint
{
    public const string Path = "/health";

    /// <summary>Name of the check of the language model; the others are the servers.</summary>
    public const string Llm = "llm";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static IHealthChecksBuilder AddMcpChecks(this IHealthChecksBuilder builder) =>
        builder
            .AddCheck<McpHealthCheck<Parlament>>("parlament")
            .AddCheck<McpHealthCheck<Perron>>("perron")
            .AddCheck<LlmHealthCheck>(Llm);

    public static IEndpointConventionBuilder MapWeibelHealth(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapHealthChecks(Path, new HealthCheckOptions
        {
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                var body = new
                {
                    status = report.Status.ToString(),
                    servers = report.Entries.Where(entry => entry.Key != Llm)
                        .Select(entry => new { name = entry.Key, status = entry.Value.Status.ToString(), description = entry.Value.Description }),
                    llm = report.Entries.TryGetValue(Llm, out var llm) ? new { status = llm.Status.ToString(), description = llm.Description } : null,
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
            return result.IsOk ? HealthCheckResult.Healthy(McpStatus.Describe(result)) : HealthCheckResult.Degraded(McpStatus.Describe(result));
        }
    }

    /// <summary>Description of the language model with accounts: each person brings key and model (spec 004, plan.md, section 2).</summary>
    public const string PerPerson = "pro Person";

    private sealed class LlmHealthCheck(LlmStatus status, WebSettings settings) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            if (settings.Auth == WebAuthMode.Accounts)
            {
                return HealthCheckResult.Healthy(PerPerson);
            }

            var result = await status.GetAsync(cancellationToken);
            return result.IsReady ? HealthCheckResult.Healthy(result.Detail) : HealthCheckResult.Degraded(result.Detail);
        }
    }
}
