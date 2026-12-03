using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Telemetry;

namespace Weibel.Agents;

/// <summary>
/// Builds every agent the same way: chat client with the run's budget and LLM spans, allowlist (filter, function
/// middleware, observer), instructions from <c>prompts/&lt;name&gt;.md</c> and a span per agent run.
/// </summary>
public static class AgentFactory
{
    /// <param name="tools">Already filtered and wrapped tools of the agent.</param>
    /// <param name="backend">For tests: replaces the LLM backend, e.g. with a fake chat client.</param>
    public static AIAgent Create(
        WeibelConfiguration configuration, string name, string model, ToolAllowlist allowlist, IList<AITool> tools, RunBudget budget, IChatClient? backend = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(allowlist);

        var chatClient = allowlist.Observe(ChatClientFactory.Create(configuration, model, budget, backend, name));
        var builder = new ChatClientAgent(chatClient, Prompts.Load(name), name, tools: tools)
            .AsBuilder()
            .UseOpenTelemetry(WeibelTelemetry.AgentSourceName, telemetry => telemetry.EnableSensitiveData = configuration.Telemetry.TraceSensitive);
        return allowlist.Guard(builder).Build();
    }
}
