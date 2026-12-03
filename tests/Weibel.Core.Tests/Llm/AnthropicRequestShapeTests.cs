using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Anthropic;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Tests.Llm;

/// <summary>
/// What the Anthropic adapter sends on the API backend (task 1.1), checked without cost: a fake HTTP handler records
/// the request and answers with a canned message.
/// </summary>
public class AnthropicRequestShapeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public sealed record Trip(string Departure, string Arrival);

    private sealed class RecordingHandler(string reply) : HttpMessageHandler
    {
        public List<JsonObject> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!.AsObject());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }
    }

    private static string Message(string text) => new JsonObject
    {
        ["id"] = "msg_1",
        ["type"] = "message",
        ["role"] = "assistant",
        ["model"] = "claude-sonnet-5-5",
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
        ["stop_reason"] = "end_turn",
        ["stop_sequence"] = null,
        ["usage"] = new JsonObject { ["input_tokens"] = 10, ["output_tokens"] = 5 },
    }.ToJsonString();

    /// <summary>
    /// Structured output goes through output_config.format and never through a forced tool_choice, which Sonnet 5.5
    /// rejects with 400 (plan.md, decision log).
    /// </summary>
    [Fact]
    public async Task Structured_output_uses_output_config_and_no_forced_tool_choice()
    {
        var handler = new RecordingHandler(Message("""{"departure":"08:59","arrival":"09:12"}"""));
        using var http = new HttpClient(handler);
        using var client = new AnthropicClient { ApiKey = "sk-ant-test", HttpClient = http, MaxRetries = 0 }.AsIChatClient("claude-sonnet-5-5", 1000);
        var tool = AIFunctionFactory.Create((string query) => "x", "find_stops", "Find stops.");

        var response = await client.GetResponseAsync<Trip>("Reise?", new ChatOptions { Tools = [tool] }, cancellationToken: Token);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("json_schema", request["output_config"]!["format"]!["type"]!.GetValue<string>());
        Assert.NotNull(request["output_config"]!["format"]!["schema"]!["properties"]!["departure"]);
        Assert.False(request.ContainsKey("tool_choice"));
        Assert.Equal("find_stops", request["tools"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("claude-sonnet-5-5", request["model"]!.GetValue<string>());
        Assert.Equal(new Trip("08:59", "09:12"), response.Result);
    }
}
