using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;

namespace Weibel.Cli;

/// <summary>What the commands use from outside; tests replace it with mocks and a fake chat client.</summary>
public sealed record CliServices(McpServerCheck McpCheck, ModelCheck ModelCheck, Func<TelemetryOptions, IDisposable> StartTelemetry)
{
    public static CliServices Default { get; } = new(new McpServerCheck(), new ModelCheck(), options => WeibelTelemetry.Start(options));
}
