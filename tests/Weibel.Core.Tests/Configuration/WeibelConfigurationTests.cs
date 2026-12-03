using Microsoft.Extensions.AI;

using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Llm.ClaudeCode;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests.Configuration;

/// <summary>Options pattern with validation (task 1.3): the variables of plan.md, section 7.</summary>
public class WeibelConfigurationTests
{
    private static WeibelConfiguration Load(params (string Name, string? Value)[] variables) =>
        WeibelConfiguration.Load(TestConfiguration.From(variables));

    private static string[] Errors(params (string Name, string? Value)[] variables) =>
        Assert.Throws<WeibelConfigurationException>(() => Load(variables)).Message.Split(Environment.NewLine);

    [Fact]
    public void Defaults_without_any_variable()
    {
        var config = Load();

        Assert.Equal(LlmBackend.ClaudeCode, config.Llm.Kind);
        Assert.Equal("claude", config.Llm.ClaudeExecutable);
        Assert.Equal("claude-sonnet-5-5", config.Models.Research);
        Assert.Equal("claude-opus-5-5", config.Models.Judge);
        Assert.Equal(["claude-sonnet-5-5", "claude-opus-5-5"], config.Models.Distinct);
        Assert.Equal(1.50m, config.Budget.MaxCostUsd);
        Assert.Equal(40, config.Budget.MaxLlmCalls);
        Assert.Equal(3, config.Workflow.MaxRejections);
        Assert.Equal(10, config.Workflow.WalkMinutes);
        Assert.Null(config.Telemetry.OtlpEndpoint);
        Assert.False(config.Telemetry.TraceSensitive);
        Assert.Equal("data", config.Data.DataDirectory);
    }

    [Fact]
    public void Defaults_point_to_the_local_mcp_servers()
    {
        var settings = Load().McpSettings;

        Assert.Equal(new Uri("http://127.0.0.1:8000/mcp"), settings.Parlament.Endpoint);
        Assert.Equal(new Uri("http://127.0.0.1:8080/mcp"), settings.Perron.Endpoint);
        Assert.Equal(TimeSpan.FromSeconds(60), settings.Timeout);
        Assert.Null(settings.RecordDirectory);
        Assert.Equal(["search_debates", "get_document", "get_business"], settings.Parlament.ExpectedTools);
        Assert.Equal(["find_stops", "plan_trip", "get_departures"], settings.Perron.ExpectedTools);
    }

    [Fact]
    public void Binds_every_variable_by_its_name()
    {
        var config = Load(
            ("WEIBEL_LLM_BACKEND", "api"),
            ("ANTHROPIC_API_KEY", " sk-ant-x "),
            ("WEIBEL_CLAUDE_EXECUTABLE", "claude.exe"),
            ("WEIBEL_MODEL_RESEARCH", "claude-haiku-5-5"),
            ("WEIBEL_MODEL_TRAVEL", "claude-haiku-5-5"),
            ("WEIBEL_MODEL_AUTHOR", "claude-opus-5-5"),
            ("WEIBEL_MODEL_REVIEWER", "claude-opus-5-5"),
            ("WEIBEL_MODEL_SINGLE", "claude-sonnet-5-5"),
            ("WEIBEL_MODEL_JUDGE", "claude-opus-5-5"),
            ("PARLAMENT_MCP_URL", "http://host.docker.internal:8000/mcp"),
            ("PERRON_MCP_URL", " http://mock-perron:8080/mcp/bahninfrastruktur "),
            ("WEIBEL_MCP_TIMEOUT_SECONDS", "15"),
            ("WEIBEL_RECORD_DIR", " tests/fixtures/sets/neu "),
            ("WEIBEL_BUDGET_MAX_COST_USD", "1.25"),
            ("WEIBEL_BUDGET_MAX_LLM_CALLS", "12"),
            ("WEIBEL_MAX_REJECTIONS", "0"),
            ("WEIBEL_WALK_MINUTES", "7"),
            ("OTEL_EXPORTER_OTLP_ENDPOINT", "http://aspire-dashboard:18889"),
            ("WEIBEL_TRACE_SENSITIVE", "true"),
            ("WEIBEL_DATA_DIR", "/data"));

        Assert.Equal(LlmBackend.Api, config.Llm.Kind);
        Assert.Equal("sk-ant-x", config.Llm.ApiKey);
        Assert.Equal("claude.exe", config.Llm.ClaudeExecutable);
        Assert.Equal(["claude-haiku-5-5", "claude-opus-5-5", "claude-sonnet-5-5"], config.Models.Distinct);
        Assert.Equal(new Uri("http://mock-perron:8080/mcp/bahninfrastruktur"), config.McpSettings.Perron.Endpoint);
        Assert.Equal(TimeSpan.FromSeconds(15), config.McpSettings.Timeout);
        Assert.Equal("tests/fixtures/sets/neu", config.McpSettings.RecordDirectory);
        Assert.Equal(1.25m, config.Budget.MaxCostUsd);
        Assert.Equal(12, config.Budget.MaxLlmCalls);
        Assert.Equal(0, config.Workflow.MaxRejections);
        Assert.Equal(7, config.Workflow.WalkMinutes);
        Assert.Equal("http://aspire-dashboard:18889", config.Telemetry.OtlpEndpoint);
        Assert.True(config.Telemetry.TraceSensitive);
        Assert.Equal("/data", config.Data.DataDirectory);
    }

    [Fact]
    public void Empty_values_mean_default()
    {
        var config = Load(("PARLAMENT_MCP_URL", ""), ("WEIBEL_MCP_TIMEOUT_SECONDS", " "), ("ANTHROPIC_API_KEY", ""), ("WEIBEL_RECORD_DIR", ""), ("OTEL_EXPORTER_OTLP_ENDPOINT", ""));

        Assert.Equal(new Uri("http://127.0.0.1:8000/mcp"), config.McpSettings.Parlament.Endpoint);
        Assert.Equal(TimeSpan.FromSeconds(60), config.McpSettings.Timeout);
        Assert.Null(config.Llm.ApiKey);
        Assert.Null(config.McpSettings.RecordDirectory);
        Assert.Null(config.Telemetry.OtlpEndpoint);
    }

    [Theory]
    [InlineData("WEIBEL_LLM_BACKEND", "openai", "WEIBEL_LLM_BACKEND muss claude-code oder api sein.")]
    [InlineData("WEIBEL_LLM_BACKEND", "api", "WEIBEL_LLM_BACKEND=api braucht ANTHROPIC_API_KEY.")]
    [InlineData("PARLAMENT_MCP_URL", "localhost:8000/mcp", "PARLAMENT_MCP_URL ist keine gültige HTTP-URL.")]
    [InlineData("PERRON_MCP_URL", "ftp://perron/mcp", "PERRON_MCP_URL ist keine gültige HTTP-URL.")]
    [InlineData("WEIBEL_MCP_TIMEOUT_SECONDS", "0", "WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein.")]
    [InlineData("WEIBEL_MCP_TIMEOUT_SECONDS", "1.5", "WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein.")]
    [InlineData("WEIBEL_MCP_TIMEOUT_SECONDS", "abc", "WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein.")]
    [InlineData("WEIBEL_BUDGET_MAX_COST_USD", "0", "WEIBEL_BUDGET_MAX_COST_USD muss zwischen 0.01 und 50 liegen.")]
    [InlineData("WEIBEL_BUDGET_MAX_COST_USD", "0,50", "WEIBEL_BUDGET_MAX_COST_USD muss zwischen 0.01 und 50 liegen.")]
    [InlineData("WEIBEL_BUDGET_MAX_LLM_CALLS", "501", "WEIBEL_BUDGET_MAX_LLM_CALLS muss eine ganze Zahl von 1 bis 500 sein.")]
    [InlineData("WEIBEL_MAX_REJECTIONS", "-1", "WEIBEL_MAX_REJECTIONS muss eine ganze Zahl von 0 bis 10 sein.")]
    [InlineData("WEIBEL_WALK_MINUTES", "90", "WEIBEL_WALK_MINUTES muss eine ganze Zahl von 0 bis 60 sein.")]
    [InlineData("OTEL_EXPORTER_OTLP_ENDPOINT", "aspire-dashboard:18889", "OTEL_EXPORTER_OTLP_ENDPOINT ist keine gültige HTTP-URL.")]
    [InlineData("WEIBEL_TRACE_SENSITIVE", "ja", "WEIBEL_TRACE_SENSITIVE muss true oder false sein.")]
    [InlineData("WEIBEL_MODEL_AUTHOR", "claude-gibts-nicht", "Kein Preis für das Modell claude-gibts-nicht: in WEIBEL_MODEL_PRICES ergänzen (modell=input,output in USD pro Million Tokens).")]
    public void Invalid_values_are_rejected_with_the_variable_name(string variable, string value, string message)
    {
        Assert.Equal([message], Errors((variable, value)));
    }

    [Fact]
    public void Reports_every_error_at_once()
    {
        var errors = Errors(("WEIBEL_LLM_BACKEND", "openai"), ("PERRON_MCP_URL", "perron"), ("WEIBEL_BUDGET_MAX_LLM_CALLS", "0"), ("WEIBEL_WALK_MINUTES", "x"));

        Assert.Equal(4, errors.Length);
        Assert.Contains(errors, error => error.StartsWith("WEIBEL_LLM_BACKEND", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("PERRON_MCP_URL", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("WEIBEL_BUDGET_MAX_LLM_CALLS", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("WEIBEL_WALK_MINUTES", StringComparison.Ordinal));
    }

    [Fact]
    public void A_key_alone_does_not_switch_to_the_api()
    {
        var config = Load(("ANTHROPIC_API_KEY", "sk-ant-x"));

        Assert.Equal(LlmBackend.ClaudeCode, config.Llm.Kind);
        Assert.IsType<ClaudeCodeChatClient>(ChatClientFactory.CreateBackend(config.Llm, "claude-sonnet-5-5"));
    }

    [Fact]
    public void Factory_creates_the_client_of_the_backend()
    {
        using var subscription = ChatClientFactory.CreateBackend(Load(("WEIBEL_CLAUDE_EXECUTABLE", "claude.exe")).Llm, "claude-sonnet-5-5");
        using var api = ChatClientFactory.CreateBackend(Load(("WEIBEL_LLM_BACKEND", "api"), ("ANTHROPIC_API_KEY", "sk-ant-x")).Llm, "claude-sonnet-5-5");

        var claudeCode = Assert.IsType<ClaudeCodeChatClient>(subscription);
        Assert.Equal("claude.exe", claudeCode.Options.Executable);
        Assert.Equal("claude-sonnet-5-5", claudeCode.Options.Model);
        Assert.Equal("claude-sonnet-5-5", api.GetService<ChatClientMetadata>()?.DefaultModelId);
    }

    [Fact]
    public void Model_prices_can_be_added_for_a_new_model()
    {
        var config = Load(("WEIBEL_MODEL_AUTHOR", "claude-neu-6"), ("WEIBEL_MODEL_PRICES", "claude-neu-6=3,15"));

        Assert.True(config.Prices.TryGet("claude-neu-6", out var price));
        Assert.Equal(new ModelPrice(3m, 15m, 0.3m, 3.75m), price);
    }
}
