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
}
