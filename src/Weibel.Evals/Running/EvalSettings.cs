using Microsoft.Extensions.Configuration;

using Weibel.Core;
using Weibel.Core.Configuration;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;
using Weibel.Evals.Scenarios;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Running;

/// <summary>Settings of the eval runner from the environment (in Docker from .env and docker-compose.yml).</summary>
/// <param name="ParlamentMock">WEIBEL_EVAL_PARLAMENT_MOCK_URL: mock MCP server of Parlament-RAG; the fixture set is appended as path.</param>
/// <param name="PerronMock">WEIBEL_EVAL_PERRON_MOCK_URL: mock MCP server of Perron.</param>
/// <param name="EvalsDirectory">WEIBEL_EVALS_DIR: holds <c>scenarios/</c> and <c>results/</c>.</param>
public sealed record EvalSettings(Uri ParlamentMock, Uri PerronMock, string EvalsDirectory)
{
    public const string DefaultParlamentMock = "http://127.0.0.1:18081/mcp";
    public const string DefaultPerronMock = "http://127.0.0.1:18082/mcp";

    public string ScenariosDirectory => Path.Combine(EvalsDirectory, "scenarios");

    public string ResultsDirectory => Path.Combine(EvalsDirectory, "results");

    /// <exception cref="WeibelConfigurationException">A URL is invalid.</exception>
    public static EvalSettings Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var errors = new List<string>();
        var parlament = Url(configuration, "WEIBEL_EVAL_PARLAMENT_MOCK_URL", DefaultParlamentMock, errors);
        var perron = Url(configuration, "WEIBEL_EVAL_PERRON_MOCK_URL", DefaultPerronMock, errors);
        if (errors.Count > 0)
        {
            throw new WeibelConfigurationException(string.Join(Environment.NewLine, errors));
        }

        return new EvalSettings(parlament!, perron!, Value(configuration, "WEIBEL_EVALS_DIR") ?? "evals");
    }

    /// <summary>The endpoint of a fixture set: <c>&lt;mock&gt;/&lt;set&gt;</c> (plan.md, section 3).</summary>
    public static Uri ForSet(Uri mock, string set)
    {
        ArgumentNullException.ThrowIfNull(mock);
        return new Uri($"{mock.ToString().TrimEnd('/')}/{Uri.EscapeDataString(set)}");
    }

    private static string? Value(IConfiguration configuration, string name) =>
        configuration[name] is { } value && value.Trim().Length > 0 ? value.Trim() : null;

    private static Uri? Url(IConfiguration configuration, string name, string fallback, List<string> errors)
    {
        var text = Value(configuration, name) ?? fallback;
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return uri;
        }

        errors.Add($"{name} ist keine gültige HTTP-URL.");
        return null;
    }
}

/// <summary>What the runner uses from outside; tests replace it with in-process mocks and fake chat clients.</summary>
public sealed record EvalServices
{
    public static EvalServices Default { get; } = new();

    /// <summary>HTTP client per MCP server; null uses the default.</summary>
    public Func<McpServerDefinition, HttpClient?> McpHttp { get; init; } = _ => null;

    /// <summary>LLM backends per scenario run; null uses the configured backend.</summary>
    public Func<Scenario, AgentBackends?> Backends { get; init; } = _ => null;

    public Func<TelemetryOptions, IDisposable> StartTelemetry { get; init; } = options => WeibelTelemetry.Start(options, "weibel-evals");

    /// <summary>Clock of the result directories; runs measure machine time with the system clock.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;
}
