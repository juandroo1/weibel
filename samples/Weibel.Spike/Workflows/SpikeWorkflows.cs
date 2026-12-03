using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;

namespace Weibel.Spike.Workflows;

// The namespace Weibel.Workflow would hide the framework's Workflow type.
using Workflow = Microsoft.Agents.AI.Workflows.Workflow;

// Spike for task 1.1: the workflow features Weibel relies on, without LLM. The learning tests in
// tests/Weibel.Workflow.Tests link this file; `weibel-spike fanout|approval` runs it.

/// <summary>Fan-out to two slow branches and a fan-in barrier (research and travel run in parallel).</summary>
public static class FanOutWorkflow
{
    public static Workflow Build(TimeSpan branchDelay)
    {
        var start = new ForwardExecutor("start");
        var research = new SlowExecutor("research", branchDelay);
        var travel = new SlowExecutor("travel", branchDelay);
        var join = new JoinExecutor("join");
        return new WorkflowBuilder(start)
            .AddFanOutEdge(start, [research, travel])
            .AddFanInBarrierEdge([research, travel], join)
            .WithOutputFrom(join)
            .Build();
    }

    private sealed class ForwardExecutor(string id) : Executor<string, string>(id)
    {
        public override ValueTask<string> HandleAsync(string message, IWorkflowContext context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(message);
    }

    private sealed class SlowExecutor(string id, TimeSpan delay) : Executor<string, string>(id)
    {
        public override async ValueTask<string> HandleAsync(string message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            await Task.Delay(delay, cancellationToken);
            return $"{Id}:{message}";
        }
    }

    // Executor<TInput> declares no output type; without the attribute YieldOutputAsync fails at run time.
    [YieldsOutput(typeof(string))]
    private sealed class JoinExecutor(string id) : Executor<string>(id)
    {
        private readonly List<string> results = [];

        public override ValueTask HandleAsync(string message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            results.Add(message);
            return ValueTask.CompletedTask;
        }

        protected override async ValueTask OnMessageDeliveryFinishedAsync(IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            if (results.Count > 0)
            {
                await context.YieldOutputAsync(string.Join(" + ", results.Order(StringComparer.Ordinal)), cancellationToken);
                results.Clear();
            }
        }
    }
}

public sealed record Draft(string Topic, int Revision, string? LastComment);

public sealed record Decision(bool Approved, string? Comment);

/// <summary>
/// Author, human approval through a request port, and rejections back to the author with the comment. The number of
/// revisions is executor state and survives a checkpoint, so approval can happen in a later process.
/// </summary>
public static class ApprovalWorkflow
{
    public const string PortId = "approval";

    public static Workflow Build()
    {
        var approval = RequestPort.Create<Draft, Decision>(PortId);
        var author = new AuthorExecutor();
        return new WorkflowBuilder(author)
            .AddEdge(author, approval)
            .AddEdge(approval, author)
            .WithOutputFrom(author)
            .Build();
    }

    /// <summary>Checkpoints as JSON files in <paramref name="directory"/>; custom message types need explicit options.</summary>
    public static (CheckpointManager Manager, FileSystemJsonCheckpointStore Store) FileCheckpoints(DirectoryInfo directory)
    {
        var store = new FileSystemJsonCheckpointStore(directory);
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        return (CheckpointManager.CreateJson(store, options), store);
    }

    private sealed class AuthorExecutor() : Executor("author")
    {
        private const string RevisionKey = "revision";
        private int revision;
        private string topic = "";

        protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
            protocolBuilder
                .ConfigureRoutes(routes => routes
                    .AddHandler<string>(StartAsync)
                    .AddHandler<Decision>(DecideAsync))
                .SendsMessage<Draft>()
                .YieldsOutput<string>();

        private async ValueTask StartAsync(string message, IWorkflowContext context, CancellationToken cancellationToken)
        {
            topic = message;
            await context.SendMessageAsync(new Draft(topic, revision, null), cancellationToken: cancellationToken);
        }

        private async ValueTask DecideAsync(Decision decision, IWorkflowContext context, CancellationToken cancellationToken)
        {
            if (decision.Approved)
            {
                await context.YieldOutputAsync($"Freigegeben: {topic} (Revision {revision})", cancellationToken);
                return;
            }

            revision++;
            await context.SendMessageAsync(new Draft(topic, revision, decision.Comment), cancellationToken: cancellationToken);
        }

        protected override async ValueTask OnCheckpointingAsync(IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            await context.QueueStateUpdateAsync(RevisionKey, revision, cancellationToken: cancellationToken);
            await context.QueueStateUpdateAsync(nameof(topic), topic, cancellationToken: cancellationToken);
        }

        protected override async ValueTask OnCheckpointRestoredAsync(IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            revision = await context.ReadStateAsync<int>(RevisionKey, cancellationToken: cancellationToken);
            topic = await context.ReadStateAsync<string>(nameof(topic), cancellationToken: cancellationToken) ?? "";
        }
    }
}
