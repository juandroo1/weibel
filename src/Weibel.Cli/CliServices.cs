using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;
using Weibel.Workflow.Runs;

namespace Weibel.Cli;

/// <summary>What the commands use from outside; tests replace it with mocks and a fake chat client.</summary>
public sealed record CliServices(McpServerCheck McpCheck, ModelCheck ModelCheck, Func<TelemetryOptions, IDisposable> StartTelemetry)
{
    public static CliServices Default { get; } = new(new McpServerCheck(), new ModelCheck(), options => WeibelTelemetry.Start(options));

    /// <summary>Clock of the intake and of the run ids.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>HTTP client per MCP server for <c>brief</c>; null uses the default.</summary>
    public Func<McpServerDefinition, HttpClient?> McpHttp { get; init; } = _ => null;

    /// <summary>LLM backends per role; null uses the configured backend.</summary>
    public AgentBackends? Backends { get; init; }

    /// <summary>The approval in the terminal (AK-6.4), writing to the given output.</summary>
    public Func<TextWriter, IApprovalPrompt> Prompt { get; init; } = output => new ConsoleApprovalPrompt(output, Console.In, !Console.IsInputRedirected);
}
