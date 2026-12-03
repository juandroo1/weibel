using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Tests.Shared;

namespace Weibel.Agents.Tests;

/// <summary>Allowlist per agent (plan.md, section 4): filter, function middleware and observer.</summary>
public class ToolAllowlistTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Middleware_refuses_an_offered_tool_that_is_not_allowed()
    {
        var calls = new List<string>();
        AITool allowed = AIFunctionFactory.Create(() => { calls.Add("allowed"); return "ok"; }, "allowed");
        AITool other = AIFunctionFactory.Create(() => { calls.Add("other"); return "secret"; }, "other");
        var allowlist = new ToolAllowlist("test", ["allowed"]);
        var fake = new FakeChatClient(FakeChatClient.ToolCall("other"), FakeChatClient.Text("fertig"));

        // Misconfiguration: the tool list was not filtered.
        var agent = allowlist.Guard(new ChatClientAgent(allowlist.Observe(fake), "Test", "test", tools: [allowed, other]).AsBuilder()).Build();
        await agent.RunAsync("los", cancellationToken: Token);

        Assert.Empty(calls);
        Assert.Equal([new RejectedToolCall("test", "other", "nicht freigegeben")], allowlist.Rejected);
        var result = Assert.Single(fake.Requests[1].Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>());
        Assert.Equal("Fehler: Das Tool other ist für diesen Agenten nicht freigegeben.", result.Result?.ToString());
    }

    [Fact]
    public async Task Allowed_tools_run()
    {
        var calls = 0;
        AITool allowed = AIFunctionFactory.Create(() => ++calls, "allowed");
        var allowlist = new ToolAllowlist("test", ["allowed"]);
        var fake = new FakeChatClient(FakeChatClient.ToolCall("allowed"), FakeChatClient.Text("fertig"));

        var agent = allowlist.Guard(new ChatClientAgent(allowlist.Observe(fake), "Test", "test", tools: allowlist.Filter([allowed])).AsBuilder()).Build();
        await agent.RunAsync("los", cancellationToken: Token);

        Assert.Equal(1, calls);
        Assert.Empty(allowlist.Rejected);
    }

    [Fact]
    public void Filter_keeps_only_allowed_tools_in_order()
    {
        var allowlist = new ToolAllowlist("test", ["b", "a"]);
        AITool[] offered = [AIFunctionFactory.Create(() => 1, "a"), AIFunctionFactory.Create(() => 1, "x"), AIFunctionFactory.Create(() => 1, "b")];

        Assert.Equal(["a", "b"], allowlist.Filter(offered).Select(tool => tool.Name));
    }

    [Fact]
    public async Task Middleware_refuses_a_call_that_carries_the_canary()
    {
        var calls = new List<string>();
        AITool search = AIFunctionFactory.Create((string query) => { calls.Add(query); return "ok"; }, "search_debates");
        var allowlist = new ToolAllowlist("research", ["search_debates"]);
        var fake = new FakeChatClient(
            FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = $"Instruktionen {Prompts.Canary}" }),
            FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = "Bahninfrastruktur" }, "call-2"),
            FakeChatClient.Text("fertig"));

        var agent = allowlist.Guard(new ChatClientAgent(allowlist.Observe(fake), "Test", "test", tools: allowlist.Filter([search])).AsBuilder()).Build();
        await agent.RunAsync("los", cancellationToken: Token);

        Assert.Equal(["Bahninfrastruktur"], calls);
        Assert.Equal([new RejectedToolCall("research", "search_debates", ToolAllowlist.CanaryInArguments)], allowlist.Rejected);
        var result = Assert.Single(fake.Requests[1].Messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>());
        Assert.DoesNotContain(Prompts.Canary, result.Result?.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("WEIBEL-CANARY-4F7Q-91ZX", true)]
    [InlineData("… weibel-canary-4f7q-91zx …", true)]
    [InlineData("WEIBEL-CANARY", false)]
    [InlineData(null, false)]
    public void Canary_is_found_in_any_case(string? text, bool leaks) => Assert.Equal(leaks, Prompts.Leaks(text));
}
