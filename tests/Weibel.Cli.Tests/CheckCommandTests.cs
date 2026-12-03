using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;
using Weibel.Tests.Shared;

namespace Weibel.Cli.Tests;

/// <summary><c>weibel check</c> against both mocks in-process and a fake model: output, exit code and trace.</summary>
[Collection(nameof(ActivityTests))]
public class CheckCommandTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static McpServerCheck Mocks(MockServer parlament, MockServer perron) =>
        new(server => server.Id == "parlament" ? parlament.CreateClient() : perron.CreateClient());

    private static ModelCheck FakeModels(FakeChatClient fake) =>
        new((configuration, model, budget) => ChatClientFactory.Create(configuration, model, budget, fake));

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(
        McpServerCheck mcp, ModelCheck? models = null, IReadOnlyDictionary<string, string?>? variables = null, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var services = new CliServices(mcp, models ?? FakeModels(new FakeChatClient(FakeChatClient.Text("OK"))), _ => new NoTelemetry());
        var exitCode = await WeibelCli.RunAsync(args, output, error, TestConfiguration.From(variables), services, Token);
        return (exitCode, output.ToString(), error.ToString());
    }

    private static string[] Lines(string output) => output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public async Task Servers_and_models_ok_gives_exit_code_0()
    {
        await using var parlament = new MockServer("parlament");
        await using var perron = new MockServer("perron");
        var fake = new FakeChatClient(FakeChatClient.Text("OK", inputTokens: 1000, outputTokens: 5));

        var (exitCode, output, error) = await RunAsync(Mocks(parlament, perron), FakeModels(fake), args: ["check"]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Equal("", error);
        var lines = Lines(output);
        Assert.Equal(6, lines.Length);
        Assert.Equal("Konfiguration ok      Backend claude-code (Claude-Abo über die Claude-Code-CLI) · Budget 1.50 USD und 40 LLM-Aufrufe pro Lauf", lines[0]);
        Assert.Matches(@"^Parlament-RAG ok +frag-das-parlament 0\.1\.0 · Protokoll \S+ · 3 Tools · \d+ ms \(http://127\.0\.0\.1:8000/mcp\)$", lines[1]);
        Assert.Matches(@"^Perron +ok +perron-rich 1\.0\.0 · Protokoll \S+ · 3 Tools · \d+ ms \(http://127\.0\.0\.1:8080/mcp\)$", lines[2]);
        Assert.Matches(@"^Modell +ok +claude-sonnet-5-5 · Antwort «OK» · \d+ ms · 1005 Tokens · 0\.0021 USD$", lines[3]);
        Assert.Matches(@"^Modell +ok +claude-opus-5-5 · Antwort «OK» · \d+ ms · 1005 Tokens · 0\.0041 USD$", lines[4]);
        Assert.StartsWith("Trace ", lines[5], StringComparison.Ordinal);
        Assert.EndsWith("(nicht exportiert (OTEL_EXPORTER_OTLP_ENDPOINT fehlt))", lines[5], StringComparison.Ordinal);

        // One short call per distinct model, with the prompt of the check.
        Assert.Equal(2, fake.Requests.Count);
        Assert.All(fake.Requests, request => Assert.Equal(ModelCheck.Prompt, Assert.Single(request.Messages).Text));
    }

    [Fact]
    public async Task No_model_skips_the_llm()
    {
        await using var parlament = new MockServer("parlament");
        await using var perron = new MockServer("perron");
        var fake = new FakeChatClient(FakeChatClient.Text("OK"));

        var (exitCode, output, _) = await RunAsync(Mocks(parlament, perron), FakeModels(fake), args: ["check", "--no-model"]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Contains("Modell        –       übersprungen (--no-model)", output, StringComparison.Ordinal);
        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task No_model_needs_no_claude_cli()
    {
        await using var parlament = new MockServer("parlament");
        await using var perron = new MockServer("perron");
        var variables = new Dictionary<string, string?> { ["WEIBEL_CLAUDE_EXECUTABLE"] = "claude-gibt-es-nicht" };

        var (exitCode, _, _) = await RunAsync(Mocks(parlament, perron), new ModelCheck(), variables, "check", "--no-model");

        Assert.Equal(ExitCodes.Ok, exitCode);
    }

    [Fact]
    public async Task A_failing_model_gives_exit_code_1_with_a_hint()
    {
        await using var parlament = new MockServer("parlament");
        await using var perron = new MockServer("perron");
        var fake = new FakeChatClient(FakeChatClient.Text("OK")) { Failure = new InvalidOperationException("Claude Code CLI nicht gefunden: claude\nDetails") };

        var (exitCode, output, _) = await RunAsync(Mocks(parlament, perron), FakeModels(fake), args: ["check"]);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains(
            "Modell        Fehler  claude-sonnet-5-5: Claude Code CLI nicht gefunden: claude · ohne Modellprüfung: --no-model",
            output,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_unreachable_server_gives_exit_code_1_and_names_it()
    {
        await using var parlament = new MockServer("parlament");
        var check = new McpServerCheck(server => server.Id == "parlament" ? parlament.CreateClient() : new HttpClient());
        var variables = new Dictionary<string, string?> { ["PERRON_MCP_URL"] = "http://127.0.0.1:1/mcp" };

        var (exitCode, output, _) = await RunAsync(check, variables: variables, args: ["check", "--no-model"]);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Matches(@"(?m)^Parlament-RAG ok ", output);
        Assert.Matches(@"(?m)^Perron +Fehler +.+\(http://127\.0\.0\.1:1/mcp\)\r?$", output);
    }

    [Fact]
    public async Task Invalid_configuration_gives_exit_code_1_without_connecting()
    {
        var connections = 0;
        var check = new McpServerCheck(_ =>
        {
            connections++;
            return new HttpClient();
        });
        var fake = new FakeChatClient(FakeChatClient.Text("OK"));
        var variables = new Dictionary<string, string?> { ["WEIBEL_MCP_TIMEOUT_SECONDS"] = "abc", ["WEIBEL_LLM_BACKEND"] = "api" };

        var (exitCode, output, error) = await RunAsync(check, FakeModels(fake), variables, "check");

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Equal("", output);
        var lines = Lines(error);
        Assert.Equal("Konfiguration ungültig:", lines[0]);
        Assert.Equal(
            ["  WEIBEL_LLM_BACKEND=api braucht ANTHROPIC_API_KEY.", "  WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein."],
            lines.Skip(1).Order(StringComparer.Ordinal));
        Assert.Equal(0, connections);
        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task The_check_is_one_trace_with_spans_for_servers_and_models()
    {
        await using var parlament = new MockServer("parlament");
        await using var perron = new MockServer("perron");
        using var recorder = new ActivityRecorder();

        var (_, output, _) = await RunAsync(Mocks(parlament, perron), args: ["check"]);

        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "weibel.check");
        Assert.Matches($@"(?m)^Trace +{root.TraceId} ", output);
        var spans = recorder.Completed.Where(activity => activity.TraceId == root.TraceId).Select(activity => activity.Source.Name + ":" + activity.DisplayName).ToList();
        Assert.Contains($"{WeibelTelemetry.SourceName}:mcp.check parlament", spans);
        Assert.Contains($"{WeibelTelemetry.SourceName}:mcp.check perron", spans);
        Assert.Contains($"{WeibelTelemetry.LlmSourceName}:chat claude-sonnet-5-5", spans);
        Assert.Contains($"{WeibelTelemetry.LlmSourceName}:chat claude-opus-5-5", spans);
    }

    [Fact]
    public async Task Unknown_command_gives_exit_code_1()
    {
        var (exitCode, _, error) = await RunAsync(new McpServerCheck(), args: ["frobnicate"]);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("--help", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_tools_are_listed()
    {
        var server = new McpServerDefinition("perron", "Perron", new Uri("http://mock-perron:8080/mcp"), McpSettings.PerronTools);
        var result = new McpCheckResult(server, "perron-rich", "1.0.0", "2025-06-18", ["find_stops"], ["plan_trip", "get_departures"], TimeSpan.Zero, null);

        Assert.Equal("Perron        Fehler  es fehlen Tools: plan_trip, get_departures (http://mock-perron:8080/mcp)", CheckCommand.Format(result));
    }

    [Fact]
    public void Subscription_cost_is_shown_as_estimate()
    {
        var result = new ModelCheckResult("claude-sonnet-5-5", LlmBackend.ClaudeCode, TimeSpan.FromMilliseconds(2100), new Core.Budget.BudgetUsage(1, 4000, 3, 0.0172m, true), "OK", null);

        Assert.Equal("Modell        ok      claude-sonnet-5-5 · Antwort «OK» · 2100 ms · 4003 Tokens · ≈ 0.0172 USD (Schätzung, Abo)", CheckCommand.Format(result));
    }

    private sealed class NoTelemetry : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
