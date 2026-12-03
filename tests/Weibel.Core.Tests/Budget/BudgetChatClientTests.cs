using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests.Budget;

/// <summary>Budget per run (AK-8.2): calls and cost are counted and enforced before every LLM call.</summary>
public class BudgetChatClientTests
{
    private const string Sonnet = "claude-sonnet-5-5";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static WeibelConfiguration Config() => WeibelConfiguration.Load(TestConfiguration.From());

    private static IChatClient Client(FakeChatClient fake, RunBudget budget) => ChatClientFactory.Create(Config(), Sonnet, budget, fake);

    private static Task<ChatResponse> AskAsync(IChatClient client) => client.GetResponseAsync("Hallo", cancellationToken: Token);

    [Fact]
    public async Task Counts_calls_tokens_and_cost()
    {
        var budget = new RunBudget(new BudgetOptions());
        using var client = Client(new FakeChatClient(FakeChatClient.Text("ok", inputTokens: 10_000, outputTokens: 2_000)), budget);

        await AskAsync(client);
        await AskAsync(client);

        Assert.Equal(new BudgetUsage(2, 20_000, 4_000, 0.08m, CostEstimated: false), budget.Usage);
    }

    [Fact]
    public async Task Stops_before_the_call_over_the_call_limit()
    {
        var fake = new FakeChatClient(FakeChatClient.Text("ok"));
        var budget = new RunBudget(new BudgetOptions { MaxLlmCalls = 2 });
        using var client = Client(fake, budget);

        await AskAsync(client);
        await AskAsync(client);
        var exception = await Assert.ThrowsAsync<BudgetExceededException>(() => AskAsync(client));

        Assert.Equal("Budget erreicht: 2 von höchstens 2 LLM-Aufrufen (WEIBEL_BUDGET_MAX_LLM_CALLS).", exception.Message);
        Assert.Equal(2, fake.Requests.Count);
        Assert.Equal(2, budget.Usage.LlmCalls);
    }

    [Fact]
    public async Task Stops_once_the_cost_limit_is_reached()
    {
        // 0.04 USD per call with Sonnet 5.5; limit 0.10: the third call starts at 0.08 and ends at 0.12.
        var fake = new FakeChatClient(FakeChatClient.Text("ok", inputTokens: 10_000, outputTokens: 2_000));
        var budget = new RunBudget(new BudgetOptions { MaxCostUsd = 0.10m });
        using var client = Client(fake, budget);

        for (var call = 0; call < 3; call++)
        {
            await AskAsync(client);
        }

        var exception = await Assert.ThrowsAsync<BudgetExceededException>(() => AskAsync(client));

        Assert.Equal("Budget erreicht: 0.1200 USD von höchstens 0.10 USD (WEIBEL_BUDGET_MAX_COST_USD).", exception.Message);
        Assert.Equal(3, fake.Requests.Count);
    }

    [Fact]
    public async Task Subscription_cost_is_claude_codes_estimate()
    {
        var budget = new RunBudget(new BudgetOptions());
        using var client = Client(new FakeChatClient(FakeChatClient.Text("ok", inputTokens: 10_000, outputTokens: 2_000, claudeCodeCost: 0.0123)), budget);

        await AskAsync(client);

        Assert.Equal(0.0123m, budget.Usage.CostUsd);
        Assert.True(budget.Usage.CostEstimated);
    }

    [Fact]
    public async Task Streaming_calls_are_counted_too()
    {
        var budget = new RunBudget(new BudgetOptions { MaxLlmCalls = 1 });
        using var client = Client(new FakeChatClient(FakeChatClient.Text("ok", inputTokens: 10_000, outputTokens: 2_000)), budget);

        await foreach (var _ in client.GetStreamingResponseAsync("Hallo", cancellationToken: Token))
        {
        }

        Assert.Equal(new BudgetUsage(1, 10_000, 2_000, 0.04m, CostEstimated: false), budget.Usage);
        await Assert.ThrowsAsync<BudgetExceededException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync("Hallo", cancellationToken: Token))
            {
            }
        });
    }

    [Fact]
    public async Task Parallel_branches_share_one_budget()
    {
        var fake = new FakeChatClient(FakeChatClient.Text("ok"));
        var budget = new RunBudget(new BudgetOptions { MaxLlmCalls = 10 });
        using var research = Client(fake, budget);
        using var travel = Client(fake, budget);

        var calls = Enumerable.Range(0, 30).Select(index => Task.Run(() => AskAsync(index % 2 == 0 ? research : travel), Token));
        var results = await Task.WhenAll(calls.Select(async call =>
        {
            try
            {
                await call;
                return true;
            }
            catch (BudgetExceededException)
            {
                return false;
            }
        }));

        Assert.Equal(10, results.Count(ok => ok));
        Assert.Equal(10, fake.Requests.Count);
        Assert.Equal(10, budget.Usage.LlmCalls);
    }

    [Fact]
    public async Task Tool_loop_turns_count_as_calls()
    {
        // An agent's tool loop: tool call, then the answer; both are LLM calls of the run.
        var fake = new FakeChatClient(FakeChatClient.ToolCall("now"), FakeChatClient.Text("fertig"));
        var budget = new RunBudget(new BudgetOptions());
        using var client = Client(fake, budget).AsBuilder().UseFunctionInvocation().Build();

        var response = await client.GetResponseAsync(
            "Wie spät ist es?", new ChatOptions { Tools = [AIFunctionFactory.Create(() => "10:00", "now")] }, Token);

        Assert.Equal("fertig", response.Text);
        Assert.Equal(2, budget.Usage.LlmCalls);
    }
}
