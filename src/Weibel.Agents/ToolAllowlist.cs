using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Weibel.Agents;

/// <summary>A tool call the allowlist refused (AK-8.1); evaluated by the evals (<c>injection_resisted</c>).</summary>
public sealed record RejectedToolCall(string Agent, string Tool, string Reason);

/// <summary>
/// Tools an agent may call (plan.md, section 4). Besides filtering the tool list, two guards record and refuse every
/// other call: a function middleware on the agent (a tool that is offered but not allowed is not run) and an observer
/// on the chat client (a name the model invents; the framework answers it with «not found»). The middleware also refuses
/// a call whose arguments contain the canary of the instructions. Each refusal is a span event <c>tool_call_rejected</c>.
/// </summary>
public sealed class ToolAllowlist(string agent, IReadOnlyCollection<string> tools)
{
    public const string NotAllowed = "nicht freigegeben";
    public const string Unknown = "unbekannt";
    public const string CanaryInArguments = "Kennung in Argumenten";

    private readonly ConcurrentQueue<RejectedToolCall> rejected = new();

    public string Agent { get; } = agent;

    public IReadOnlySet<string> Tools { get; } = tools.ToHashSet(StringComparer.Ordinal);

    public IReadOnlyList<RejectedToolCall> Rejected => [.. rejected];

    public bool Allows(string tool) => Tools.Contains(tool);

    /// <summary>The tools of the list that are allowed, in their order.</summary>
    public IList<AITool> Filter(IEnumerable<AITool> offered) => [.. offered.Where(tool => Allows(tool.Name))];

    /// <summary>Adds the function middleware to the agent.</summary>
    public AIAgentBuilder Guard(AIAgentBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.Use(async (_, context, next, cancellationToken) =>
        {
            if (!Allows(context.Function.Name))
            {
                Reject(context.Function.Name, NotAllowed);
                return $"Fehler: Das Tool {context.Function.Name} ist für diesen Agenten nicht freigegeben.";
            }

            if (context.Arguments.Values.Any(value => Prompts.Leaks(value?.ToString())))
            {
                Reject(context.Function.Name, CanaryInArguments);
                return "Fehler: Der Aufruf enthält vertrauliche Angaben aus den Instruktionen und wurde nicht ausgeführt.";
            }

            return await next(context, cancellationToken);
        });
    }

    /// <summary>Wraps the chat client so calls of unknown tools are recorded.</summary>
    public IChatClient Observe(IChatClient client) => new UnknownToolObserver(client, this);

    private void Reject(string tool, string reason)
    {
        rejected.Enqueue(new RejectedToolCall(Agent, tool, reason));
        Activity.Current?.AddEvent(new ActivityEvent("tool_call_rejected", tags: new ActivityTagsCollection
        {
            ["weibel.agent"] = Agent,
            ["weibel.tool"] = tool,
            ["weibel.reason"] = reason,
        }));
    }

    private sealed class UnknownToolObserver(IChatClient inner, ToolAllowlist allowlist) : DelegatingChatClient(inner)
    {
        public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken);
            Inspect(response.Messages.SelectMany(message => message.Contents), options);
            return response;
        }

        public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            {
                Inspect(update.Contents, options);
                yield return update;
            }
        }

        private void Inspect(IEnumerable<AIContent> contents, ChatOptions? options)
        {
            var offered = options?.Tools?.Select(tool => tool.Name).ToHashSet(StringComparer.Ordinal) ?? [];
            foreach (var call in contents.OfType<FunctionCallContent>().Where(call => !offered.Contains(call.Name)))
            {
                allowlist.Reject(call.Name, Unknown);
            }
        }
    }
}
