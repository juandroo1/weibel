using System.ComponentModel.DataAnnotations;

using Microsoft.Extensions.AI;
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
    public string ScenariosDirectory => Path.Combine(EvalsDirectory, "scenarios");

    public string ResultsDirectory => Path.Combine(EvalsDirectory, "results");

    /// <summary>Bound and validated like the settings of a run (<see cref="EvalsOptions"/>).</summary>
    /// <exception cref="WeibelConfigurationException">A URL is invalid.</exception>
    public static EvalSettings Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = new EvalsOptions();
        configuration.Bind(options);
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(options, new ValidationContext(options), errors, validateAllProperties: true))
        {
            throw new WeibelConfigurationException(string.Join(Environment.NewLine, errors.Select(error => error.ErrorMessage)));
        }

        var directory = string.IsNullOrWhiteSpace(options.EvalsDirectory) ? "evals" : options.EvalsDirectory.Trim();
        return new EvalSettings(new Uri(options.ParlamentMockUrl.Trim()), new Uri(options.PerronMockUrl.Trim()), directory);
    }

    /// <summary>The endpoint of a fixture set: <c>&lt;mock&gt;/&lt;set&gt;</c> (plan.md, section 3).</summary>
    public static Uri ForSet(Uri mock, string set)
    {
        ArgumentNullException.ThrowIfNull(mock);
        return new Uri($"{mock.ToString().TrimEnd('/')}/{Uri.EscapeDataString(set)}");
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

    /// <summary>LLM backend of the judge; null uses the configured backend.</summary>
    public Func<IChatClient?> JudgeBackend { get; init; } = () => null;

    public Func<TelemetryOptions, IDisposable> StartTelemetry { get; init; } = options => WeibelTelemetry.Start(options, "weibel-evals");

    /// <summary>Clock of the result directories; runs measure machine time with the system clock.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;
}
