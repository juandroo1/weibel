using System.ComponentModel.DataAnnotations;

using Microsoft.Extensions.Configuration;

using Weibel.Core.Llm;

namespace Weibel.Core.Configuration;

// Settings of plan.md, section 7. Every property is bound to its environment variable by name
// ([ConfigurationKeyName]) and validated when the configuration is loaded (WeibelConfiguration.Load).

/// <summary>Backend for all LLM calls (AK-8.4).</summary>
public sealed class LlmOptions
{
    public const string ClaudeCode = "claude-code";
    public const string Api = "api";

    [ConfigurationKeyName("WEIBEL_LLM_BACKEND")]
    [RegularExpression("^(claude-code|api)$", ErrorMessage = "WEIBEL_LLM_BACKEND muss claude-code oder api sein.")]
    public string Backend { get; set; } = ClaudeCode;

    [ConfigurationKeyName("ANTHROPIC_API_KEY")]
    public string? ApiKey { get; set; }

    [ConfigurationKeyName("WEIBEL_CLAUDE_EXECUTABLE")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_CLAUDE_EXECUTABLE darf nicht leer sein.")]
    public string ClaudeExecutable { get; set; } = "claude";

    public LlmBackend Kind => Backend == Api ? LlmBackend.Api : LlmBackend.ClaudeCode;
}

/// <summary>Model per role (plan.md, section 8: in the comparison all roles use the same model).</summary>
public sealed class ModelOptions
{
    public const string DefaultModel = "claude-sonnet-5-5";
    public const string DefaultJudge = "claude-opus-5-5";

    [ConfigurationKeyName("WEIBEL_MODEL_RESEARCH")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_MODEL_RESEARCH darf nicht leer sein.")]
    public string Research { get; set; } = DefaultModel;

    [ConfigurationKeyName("WEIBEL_MODEL_TRAVEL")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_MODEL_TRAVEL darf nicht leer sein.")]
    public string Travel { get; set; } = DefaultModel;

    [ConfigurationKeyName("WEIBEL_MODEL_AUTHOR")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_MODEL_AUTHOR darf nicht leer sein.")]
    public string Author { get; set; } = DefaultModel;

    [ConfigurationKeyName("WEIBEL_MODEL_REVIEWER")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_MODEL_REVIEWER darf nicht leer sein.")]
    public string Reviewer { get; set; } = DefaultModel;

    [ConfigurationKeyName("WEIBEL_MODEL_SINGLE")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_MODEL_SINGLE darf nicht leer sein.")]
    public string Single { get; set; } = DefaultModel;

    [ConfigurationKeyName("WEIBEL_MODEL_JUDGE")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_MODEL_JUDGE darf nicht leer sein.")]
    public string Judge { get; set; } = DefaultJudge;

    /// <summary>Every model in use, each once, in role order.</summary>
    public IReadOnlyList<string> Distinct => [.. new[] { Research, Travel, Author, Reviewer, Single, Judge }.Distinct(StringComparer.Ordinal)];
}

/// <summary>Price overrides per model; the defaults are in <see cref="ModelPrices"/>.</summary>
public sealed class PricingOptions
{
    /// <summary>
    /// <c>model=input,output[,cache_read,cache_write];…</c> in USD per million tokens, e.g.
    /// <c>claude-sonnet-5-5=2,10,0.1,2.5</c>. Overrides or adds to the built-in table.
    /// </summary>
    [ConfigurationKeyName("WEIBEL_MODEL_PRICES")]
    public string? Prices { get; set; }
}

/// <summary>Endpoints and timeout of the MCP servers, recording (plan.md, section 3).</summary>
public sealed class McpOptions
{
    [ConfigurationKeyName("PARLAMENT_MCP_URL")]
    [HttpUrl(ErrorMessage = "PARLAMENT_MCP_URL ist keine gültige HTTP-URL.")]
    public string ParlamentUrl { get; set; } = "http://127.0.0.1:8000/mcp";

    [ConfigurationKeyName("PERRON_MCP_URL")]
    [HttpUrl(ErrorMessage = "PERRON_MCP_URL ist keine gültige HTTP-URL.")]
    public string PerronUrl { get; set; } = "http://127.0.0.1:8080/mcp";

    [ConfigurationKeyName("WEIBEL_MCP_TIMEOUT_SECONDS")]
    [Range(1, 600, ErrorMessage = "WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein.")]
    public int TimeoutSeconds { get; set; } = 60;

    [ConfigurationKeyName("WEIBEL_RECORD_DIR")]
    public string? RecordDirectory { get; set; }
}

/// <summary>Budget per run (AK-8.2).</summary>
public sealed class BudgetOptions
{
    [ConfigurationKeyName("WEIBEL_BUDGET_MAX_COST_USD")]
    [Range(typeof(decimal), "0.01", "50", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "WEIBEL_BUDGET_MAX_COST_USD muss zwischen 0.01 und 50 liegen.")]
    public decimal MaxCostUsd { get; set; } = 1.50m;

    [ConfigurationKeyName("WEIBEL_BUDGET_MAX_LLM_CALLS")]
    [Range(1, 500, ErrorMessage = "WEIBEL_BUDGET_MAX_LLM_CALLS muss eine ganze Zahl von 1 bis 500 sein.")]
    public int MaxLlmCalls { get; set; } = 40;
}

/// <summary>Approval and travel settings of the workflow (AK-6.2, AK-1.1).</summary>
public sealed class WorkflowOptions
{
    [ConfigurationKeyName("WEIBEL_MAX_REJECTIONS")]
    [Range(0, 10, ErrorMessage = "WEIBEL_MAX_REJECTIONS muss eine ganze Zahl von 0 bis 10 sein.")]
    public int MaxRejections { get; set; } = 3;

    [ConfigurationKeyName("WEIBEL_WALK_MINUTES")]
    [Range(0, 60, ErrorMessage = "WEIBEL_WALK_MINUTES muss eine ganze Zahl von 0 bis 60 sein.")]
    public int WalkMinutes { get; set; } = 10;
}

/// <summary>OpenTelemetry export (AK-9.1).</summary>
public sealed class TelemetryOptions
{
    /// <summary>OTLP/gRPC endpoint, e.g. the Aspire Dashboard; without it nothing is exported.</summary>
    [ConfigurationKeyName("OTEL_EXPORTER_OTLP_ENDPOINT")]
    [HttpUrl(ErrorMessage = "OTEL_EXPORTER_OTLP_ENDPOINT ist keine gültige HTTP-URL.")]
    public string? OtlpEndpoint { get; set; }

    /// <summary>Prompts, answers and tool arguments in the trace; only for a local trace, off by default.</summary>
    [ConfigurationKeyName("WEIBEL_TRACE_SENSITIVE")]
    [Display(Description = "WEIBEL_TRACE_SENSITIVE muss true oder false sein.")]
    public bool TraceSensitive { get; set; }
}

/// <summary>Runs, checkpoints and outputs.</summary>
public sealed class DataOptions
{
    [ConfigurationKeyName("WEIBEL_DATA_DIR")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_DATA_DIR darf nicht leer sein.")]
    public string DataDirectory { get; set; } = "data";
}

/// <summary>Settings of the eval runner (Weibel.Evals, task 3.2); not part of a run's configuration.</summary>
public sealed class EvalsOptions
{
    /// <summary>Mock MCP server of Parlament-RAG in the mode <c>recorded</c>; the fixture set is appended as path.</summary>
    [ConfigurationKeyName("WEIBEL_EVAL_PARLAMENT_MOCK_URL")]
    [HttpUrl(ErrorMessage = "WEIBEL_EVAL_PARLAMENT_MOCK_URL ist keine gültige HTTP-URL.")]
    public string ParlamentMockUrl { get; set; } = "http://127.0.0.1:18081/mcp";

    [ConfigurationKeyName("WEIBEL_EVAL_PERRON_MOCK_URL")]
    [HttpUrl(ErrorMessage = "WEIBEL_EVAL_PERRON_MOCK_URL ist keine gültige HTTP-URL.")]
    public string PerronMockUrl { get; set; } = "http://127.0.0.1:18082/mcp";

    /// <summary>Holds <c>scenarios/</c> and <c>results/</c>.</summary>
    [ConfigurationKeyName("WEIBEL_EVALS_DIR")]
    public string? EvalsDirectory { get; set; }
}

/// <summary>An absolute http or https URL; null is valid (optional setting).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class HttpUrlAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is null || (value is string text && Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));
}
