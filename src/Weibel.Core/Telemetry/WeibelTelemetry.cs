using System.Diagnostics;

using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using Weibel.Core.Configuration;

namespace Weibel.Core.Telemetry;

/// <summary>
/// OpenTelemetry for Weibel (AK-9.1): one tracer per process, exported over OTLP to the Aspire Dashboard.
/// Sources: Weibel's own (commands, LLM calls, MCP tool calls) and those of the Agent Framework.
/// </summary>
public static class WeibelTelemetry
{
    public const string ServiceName = "weibel";

    /// <summary>Commands and workflow runs.</summary>
    public const string SourceName = "Weibel";

    /// <summary>LLM calls (OpenTelemetryChatClient, with tokens) and the tool calls of the agents' tool loop.</summary>
    public const string LlmSourceName = "Weibel.Llm";

    /// <summary>Agent runs (OpenTelemetryAgent).</summary>
    public const string AgentSourceName = "Weibel.Agents";

    public static readonly ActivitySource Source = new(SourceName);

    /// <summary>Starts the tracer; dispose it before the process ends so every span is exported.</summary>
    public static TracerProvider Start(TelemetryOptions options, string serviceName = ServiceName)
    {
        ArgumentNullException.ThrowIfNull(options);

        var builder = Sdk.CreateTracerProviderBuilder()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .AddSource($"{SourceName}*", "Microsoft.Agents.AI*", "Experimental.Microsoft.Agents.AI*");
        if (!string.IsNullOrWhiteSpace(options.OtlpEndpoint))
        {
            builder.AddOtlpExporter(exporter => exporter.Endpoint = new Uri(options.OtlpEndpoint));
        }

        return builder.Build();
    }
}
