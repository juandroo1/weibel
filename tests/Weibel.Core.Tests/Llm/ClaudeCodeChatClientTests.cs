using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using Weibel.Core.Llm.ClaudeCode;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests.Llm;

public class ClaudeCodeChatClientTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static (ClaudeCodeChatClient Client, FakeProcessRunner Runner) Create(Action<FakeProcessRunner> replies, string? effort = null)
    {
        var runner = new FakeProcessRunner();
        replies(runner);
        return (new ClaudeCodeChatClient(new ClaudeCodeOptions("claude-sonnet-5-5") { Effort = effort }, runner), runner);
    }

    private static string Argument(ProcessSpec spec, string name) => spec.Arguments[spec.Arguments.ToList().IndexOf(name) + 1];

    private static AIFunction GetBusiness() =>
        AIFunctionFactory.Create((string business_number) => $"Geschäft {business_number}", "get_business", "Business by number.");

    [Fact]
    public async Task Calls_claude_print_mode_without_tools_mcp_or_customizations()
    {
        var (client, runner) = Create(r => r.ReplyStructured(null, "Bern"));

        var response = await client.GetResponseAsync([new(ChatRole.User, "Hauptstadt?")], new ChatOptions { Instructions = "Antworte kurz." }, Token);

        var spec = Assert.Single(runner.Calls);
        Assert.Equal("claude", spec.FileName);
        Assert.Equal("-p", spec.Arguments[0]);
        Assert.Equal("json", Argument(spec, "--output-format"));
        Assert.Equal("claude-sonnet-5-5", Argument(spec, "--model"));
        Assert.Equal("", Argument(spec, "--tools"));
        Assert.Contains("--safe-mode", spec.Arguments);
        Assert.Contains("--no-session-persistence", spec.Arguments);
        Assert.Contains("--strict-mcp-config", spec.Arguments);
        Assert.DoesNotContain("--json-schema", spec.Arguments);
        Assert.DoesNotContain("--effort", spec.Arguments);
        Assert.Equal("Hauptstadt?", spec.Stdin);
        Assert.Equal("Antworte kurz.", Assert.Single(runner.SystemPrompts));
        Assert.Equal("Bern", response.Text);
        Assert.Equal(ChatFinishReason.Stop, response.FinishReason);
    }

    [Fact]
    public async Task Passes_effort_and_model_override()
    {
        var (client, runner) = Create(r => r.ReplyStructured(null, "ok"), effort: "low");

        await client.GetResponseAsync([new(ChatRole.User, "x")], new ChatOptions { ModelId = "claude-opus-5-5" }, Token);

        Assert.Equal("low", Argument(runner.Calls[0], "--effort"));
        Assert.Equal("claude-opus-5-5", Argument(runner.Calls[0], "--model"));
    }

    [Fact]
    public void Environment_drops_api_key_and_session_variables_but_keeps_the_rest()
    {
        var source = new Hashtable
        {
            ["ANTHROPIC_API_KEY"] = "sk-ant-secret",
            ["ANTHROPIC_BASE_URL"] = "https://proxy",
            ["CLAUDECODE"] = "1",
            ["CLAUDE_CODE_ENTRYPOINT"] = "cli",
            ["CLAUDE_CODE_OAUTH_TOKEN"] = "token",
            ["CLAUDE_CODE_SESSION_ID"] = "abc",
            ["CLAUDE_CODE_GIT_BASH_PATH"] = @"C:\Git\bin\bash.exe",
            ["PATH"] = "/usr/bin",
        };

        var environment = ClaudeCodeChatClient.Environment(source);

        Assert.Equal(["CLAUDE_CODE_GIT_BASH_PATH", "PATH"], environment.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Structured_output_without_tools_uses_the_requested_schema()
    {
        var (client, runner) = Create(r => r.ReplyStructured(new JsonObject { ["title"] = "Bahn" }));
        var format = ChatResponseFormat.ForJsonSchema(JsonDocument.Parse("""{"$schema":"x","type":"object","properties":{"title":{"type":"string"}}}""").RootElement);

        var response = await client.GetResponseAsync([new(ChatRole.User, "Titel?")], new ChatOptions { ResponseFormat = format }, Token);

        var schema = JsonNode.Parse(Argument(runner.Calls[0], "--json-schema"))!.AsObject();
        Assert.False(schema.ContainsKey("$schema"));
        Assert.Equal("object", schema["type"]!.GetValue<string>());
        Assert.Equal("""{"title":"Bahn"}""", response.Text);
    }

    [Fact]
    public async Task References_in_the_answer_schema_are_inlined_before_it_is_wrapped()
    {
        // MEAI points to the first use of a type used twice; inside the reply wrapper that pointer would not resolve.
        var (client, runner) = Create(r => r.ReplyToolCalls(("get_business", """{"business_number":"24.045"}""")));
        var format = ChatResponseFormat.ForJsonSchema(JsonDocument.Parse("""
            {"type":"object","properties":{
              "a":{"type":"object","properties":{"legs":{"type":"array","items":{"type":"string"}}}},
              "b":{"type":"object","properties":{"legs":{"description":"Teilstrecken","$ref":"#/properties/a/properties/legs","items":{}}}}}}
            """).RootElement);

        await client.GetResponseAsync([new(ChatRole.User, "?")], new ChatOptions { Tools = [GetBusiness()], ResponseFormat = format }, Token);

        var schema = Argument(runner.Calls[0], "--json-schema");
        Assert.DoesNotContain("$ref", schema, StringComparison.Ordinal);
        var legs = JsonNode.Parse(schema)!["properties"]!["answer"]!["anyOf"]![0]!["properties"]!["b"]!["properties"]!["legs"]!;
        Assert.Equal("""{"type":"array","items":{"type":"string"},"description":"Teilstrecken"}""", legs.ToJsonString());
    }

    [Fact]
    public async Task Tool_calls_in_the_reply_become_function_calls()
    {
        var (client, runner) = Create(r => r.ReplyToolCalls(("get_business", """{"business_number":"24.045"}""")));

        var response = await client.GetResponseAsync([new(ChatRole.User, "24.045?")], new ChatOptions { Tools = [GetBusiness()] }, Token);

        Assert.Equal(ChatFinishReason.ToolCalls, response.FinishReason);
        var call = Assert.IsType<FunctionCallContent>(Assert.Single(response.Messages.Single().Contents));
        Assert.Equal("get_business", call.Name);
        Assert.Equal("24.045", call.Arguments!["business_number"]!.ToString());
        Assert.StartsWith("call_", call.CallId, StringComparison.Ordinal);

        var schema = JsonNode.Parse(Argument(runner.Calls[0], "--json-schema"))!;
        Assert.Equal("get_business", schema["properties"]!["tool_calls"]!["items"]!["properties"]!["name"]!["enum"]![0]!.GetValue<string>());
        var system = runner.SystemPrompts[0];
        Assert.Contains("## get_business", system, StringComparison.Ordinal);
        Assert.Contains("\"business_number\"", system, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_tool_arguments_are_reported_on_the_call()
    {
        var (client, _) = Create(r => r.ReplyToolCalls(("get_business", "not json")));

        var response = await client.GetResponseAsync([new(ChatRole.User, "x")], new ChatOptions { Tools = [GetBusiness()] }, Token);

        var call = Assert.IsType<FunctionCallContent>(response.Messages.Single().Contents.Single());
        Assert.IsType<JsonException>(call.Exception, exactMatch: false);
    }

    [Fact]
    public async Task Tool_results_go_back_as_a_conversation()
    {
        var (client, runner) = Create(r => r.ReplyAnswer("Es geht um die Bahn."));
        List<ChatMessage> history =
        [
            new(ChatRole.System, "Du recherchierst."),
            new(ChatRole.User, "Worum geht es bei 24.045?"),
            new(ChatRole.Assistant, [new FunctionCallContent("call_1", "get_business", new Dictionary<string, object?> { ["business_number"] = "24.045" })]),
            new(ChatRole.Tool, [new FunctionResultContent("call_1", "Finanzierung der Bahninfrastruktur")]),
        ];

        var response = await client.GetResponseAsync(history, new ChatOptions { Tools = [GetBusiness()] }, Token);

        var stdin = runner.Calls[0].Stdin!;
        Assert.Contains("[user]\nWorum geht es bei 24.045?", stdin, StringComparison.Ordinal);
        Assert.Contains("[tool call call_1] get_business {\"business_number\":\"24.045\"}", stdin, StringComparison.Ordinal);
        Assert.Contains("<tool_result call_id=\"call_1\">\nFinanzierung der Bahninfrastruktur\n</tool_result>", stdin, StringComparison.Ordinal);
        Assert.StartsWith("Du recherchierst.", runner.SystemPrompts[0], StringComparison.Ordinal);
        Assert.Equal("Es geht um die Bahn.", response.Text);
        Assert.Equal(ChatFinishReason.Stop, response.FinishReason);
    }

    [Fact]
    public async Task Reports_tokens_model_and_estimated_cost()
    {
        var (client, _) = Create(r => r.ReplyStructured(null, "ok"));

        var response = await client.GetResponseAsync([new(ChatRole.User, "x")], cancellationToken: Token);

        Assert.Equal("claude-sonnet-5-5", response.ModelId);
        Assert.Equal(4 + 1463 + 1551, response.Usage!.InputTokenCount);
        Assert.Equal(163, response.Usage.OutputTokenCount);
        Assert.Equal(1463, response.Usage.CachedInputTokenCount);
        Assert.Equal(0.0125, response.AdditionalProperties![ClaudeCodeChatClient.CostProperty]);
    }

    [Fact]
    public async Task Refusal_ends_with_content_filter()
    {
        var (client, _) = Create(r => r.ReplyStructured(null, "Nein.", stopReason: "refusal"));

        var response = await client.GetResponseAsync([new(ChatRole.User, "x")], cancellationToken: Token);

        Assert.Equal(ChatFinishReason.ContentFilter, response.FinishReason);
    }

    [Fact]
    public async Task Errors_of_the_cli_become_clear_exceptions()
    {
        var notLoggedIn = new JsonObject { ["is_error"] = true, ["result"] = "Not logged in · Please run /login" }.ToJsonString();
        var (client, _) = Create(r => r
            .Reply(new ProcessResult(1, notLoggedIn, ""))
            .Reply(new ProcessResult(2, "", "boom")));

        var loginError = await Assert.ThrowsAsync<ClaudeCodeException>(() => client.GetResponseAsync([new(ChatRole.User, "x")], cancellationToken: Token));
        var crash = await Assert.ThrowsAsync<ClaudeCodeException>(() => client.GetResponseAsync([new(ChatRole.User, "x")], cancellationToken: Token));

        Assert.Contains("Not logged in", loginError.Message, StringComparison.Ordinal);
        Assert.Contains("claude auth status", loginError.Message, StringComparison.Ordinal);
        Assert.Equal("Claude Code beendet mit Code 2: boom", crash.Message);
    }

    [Fact]
    public async Task Missing_cli_points_to_the_api_backend()
    {
        var client = new ClaudeCodeChatClient(new ClaudeCodeOptions("claude-sonnet-5-5") { Executable = "weibel-no-such-claude" });

        var exception = await Assert.ThrowsAsync<ClaudeCodeException>(() => client.GetResponseAsync([new(ChatRole.User, "x")], cancellationToken: Token));

        Assert.Contains("WEIBEL_LLM_BACKEND=api", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Streaming_returns_the_complete_reply()
    {
        var (client, _) = Create(r => r.ReplyStructured(null, "Bern"));

        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync([new(ChatRole.User, "x")], cancellationToken: Token))
        {
            updates.Add(update);
        }

        Assert.Equal("Bern", updates.ToChatResponse().Text);
    }
}
