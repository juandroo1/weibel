using System.Text.Json.Nodes;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Core.Llm.ClaudeCode;
using Weibel.Tests.Shared;

namespace Weibel.Agents.Tests;

/// <summary>
/// An Agent Framework agent on the subscription backend (task 1.1): the framework runs the tool loop and parses
/// structured output, Weibel's tools are executed in-process, Claude Code only answers.
/// </summary>
public class AgentOnClaudeCodeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public sealed record BusinessSummary(string Number, string Title);

    private static ChatClientAgent Agent(FakeProcessRunner runner, List<string> toolCalls)
    {
        var chatClient = new ClaudeCodeChatClient(new ClaudeCodeOptions("claude-sonnet-5-5"), runner);
        var tool = AIFunctionFactory.Create(
            (string business_number) =>
            {
                toolCalls.Add(business_number);
                return "Finanzierung des Betriebs und Substanzerhalts der Bahninfrastruktur";
            },
            "get_business",
            "Business by number.");
        return new ChatClientAgent(chatClient, "Du recherchierst Geschäfte.", "research", tools: [tool]);
    }

    [Fact]
    public async Task Framework_executes_the_tool_and_returns_the_answer()
    {
        var runner = new FakeProcessRunner()
            .ReplyToolCalls(("get_business", """{"business_number":"24.045"}"""))
            .ReplyAnswer("Es geht um die Finanzierung der Bahninfrastruktur.");
        List<string> toolCalls = [];

        var response = await Agent(runner, toolCalls).RunAsync("Worum geht es bei 24.045?", cancellationToken: Token);

        Assert.Equal(["24.045"], toolCalls);
        Assert.Equal("Es geht um die Finanzierung der Bahninfrastruktur.", response.Text);
        Assert.Equal(2, runner.Calls.Count);
        Assert.Contains("Finanzierung des Betriebs und Substanzerhalts", runner.Calls[1].Stdin, StringComparison.Ordinal);
        Assert.Equal(2 * (4 + 1463 + 1551), response.Usage!.InputTokenCount);
    }

    [Fact]
    public async Task Structured_output_with_tools_is_parsed_into_the_type()
    {
        var runner = new FakeProcessRunner()
            .ReplyToolCalls(("get_business", """{"business_number":"24.045"}"""))
            .ReplyAnswer(new JsonObject { ["number"] = "24.045", ["title"] = "Bahninfrastruktur" });
        List<string> toolCalls = [];

        var response = await Agent(runner, toolCalls).RunAsync<BusinessSummary>("Titel von 24.045?", cancellationToken: Token);

        Assert.Equal(new BusinessSummary("24.045", "Bahninfrastruktur"), response.Result);
        var schema = JsonNode.Parse(runner.Calls[0].Arguments[runner.Calls[0].Arguments.ToList().IndexOf("--json-schema") + 1])!;
        var answer = schema["properties"]!["answer"]!["anyOf"]![0]!;
        Assert.NotNull(answer["properties"]!["number"]);
    }
}
