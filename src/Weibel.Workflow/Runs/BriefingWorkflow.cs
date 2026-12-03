using System.Diagnostics;

using Microsoft.Agents.AI.Workflows;

using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Review;
using Weibel.Agents.Travel;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Workflow.Checks;
using Weibel.Workflow.Output;

namespace Weibel.Workflow.Runs;

// The namespace Weibel.Workflow would hide the framework's Workflow type.
using Workflow = Microsoft.Agents.AI.Workflows.Workflow;

/// <summary>
/// The workflow of a run (plan.md, section 1): research and travel in parallel (fan-out, fan-in), then author and
/// fact check, then the human approval through a request port. A rejection goes back to the author with the comment
/// and starts the fact check again (AK-6.2); the run's state is kept in each checkpoint (AK-6.3).
/// </summary>
public static class BriefingWorkflow
{
    public const string Name = "weibel-briefing";
    public const string ApprovalPortId = "approval";

    /// <summary>Source of the framework's workflow spans (invoke_workflow, executor.process, message.send).</summary>
    public static readonly ActivitySource TelemetrySource = new($"{WeibelTelemetry.SourceName}.Workflow");

    public static Workflow Build(RunServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var start = new StartExecutor();
        var research = new ResearchExecutor(services);
        var travel = new TravelExecutor(services);
        var briefing = new BriefingExecutor(services);
        var approval = RequestPort.Create<ApprovalRequest, ApprovalDecision>(ApprovalPortId);
        return new WorkflowBuilder(start)
            .WithName(Name)
            .AddFanOutEdge(start, [research, travel])
            .AddFanInBarrierEdge([research, travel], briefing)
            .AddEdge(briefing, approval)
            .AddEdge(approval, briefing)
            .WithOutputFrom(briefing)
            .WithOpenTelemetry(activitySource: TelemetrySource)
            .Build();
    }

    private static async Task<(T Result, StepTiming Step)> Timed<T>(TimeProvider clock, string name, Func<Task<T>> work)
    {
        var startedAt = clock.GetUtcNow();
        var started = clock.GetTimestamp();
        var result = await work();
        return (result, new StepTiming(name, startedAt, clock.GetElapsedTime(started).TotalSeconds));
    }

    private sealed class StartExecutor() : Executor<BriefingRequest, BriefingRequest>("start")
    {
        public override ValueTask<BriefingRequest> HandleAsync(BriefingRequest message, IWorkflowContext context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(message);
    }

    private sealed class ResearchExecutor(RunServices services) : Executor<BriefingRequest, ResearchDone>("research")
    {
        public override async ValueTask<ResearchDone> HandleAsync(BriefingRequest message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            var tools = services.ParlamentTools ?? throw new InvalidOperationException("Recherche ohne Verbindung zu Parlament-RAG.");
            var agent = new ResearchAgent(services.Configuration, tools, services.Sources, services.Budget, services.Backends.Research);
            var (findings, step) = await Timed(services.Clock, "research", () => agent.RunAsync(message, cancellationToken));
            return new ResearchDone(message, findings, step);
        }
    }

    private sealed class TravelExecutor(RunServices services) : Executor<BriefingRequest, TravelDone>("travel")
    {
        public override async ValueTask<TravelDone> HandleAsync(BriefingRequest message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            var tools = services.PerronTools ?? throw new InvalidOperationException("Reiseplanung ohne Verbindung zu Perron.");
            var agent = new TravelAgent(services.Configuration, tools, services.TravelLog, services.Budget, services.Backends.Travel);
            var (plan, step) = await Timed(services.Clock, "travel", () => agent.RunAsync(message, cancellationToken));
            return new TravelDone(plan, step);
        }
    }

    /// <summary>Author, fact check and approval; the only executor with state.</summary>
    private sealed class BriefingExecutor(RunServices services) : Executor("briefing")
    {
        private const string StateKey = "run";

        private ResearchDone? research;
        private TravelDone? travel;
        private RunState? state;

        protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
            protocolBuilder
                .ConfigureRoutes(routes => routes
                    .AddHandler<ResearchDone>(OnResearchAsync)
                    .AddHandler<TravelDone>(OnTravelAsync)
                    .AddHandler<ApprovalDecision>(DecideAsync))
                .SendsMessage<ApprovalRequest>()
                .YieldsOutput<RunOutcome>();

        private ValueTask OnResearchAsync(ResearchDone message, IWorkflowContext context, CancellationToken cancellationToken)
        {
            research = message;
            return ContinueAsync(context, cancellationToken);
        }

        private ValueTask OnTravelAsync(TravelDone message, IWorkflowContext context, CancellationToken cancellationToken)
        {
            travel = message;
            return ContinueAsync(context, cancellationToken);
        }

        /// <summary>Once both branches are in (fan-in): author and fact check, then the first approval request.</summary>
        private async ValueTask ContinueAsync(IWorkflowContext context, CancellationToken cancellationToken)
        {
            if (research is null || travel is null || state is not null)
            {
                return;
            }

            var request = research.Request;
            var (check, step) = await Timed(services.Clock, "factcheck", () => FactCheck().RunAsync(request, research.Findings, travel.Plan, null, cancellationToken));
            state = new RunState(
                request, research.Findings, travel.Plan, check, 0, services.Sources.Snapshot(), services.Budget.Usage, services.Budget.Agents,
                [research.Step, travel.Step, step], [Summary(0, check)], []);
            await RequestApprovalAsync(context, cancellationToken);
        }

        private async ValueTask DecideAsync(ApprovalDecision decision, IWorkflowContext context, CancellationToken cancellationToken)
        {
            var current = (state ?? throw new InvalidOperationException("Entscheid ohne Briefing.")) with
            {
                Approvals = [.. state.Approvals, new ApprovalRecord(decision.Approved, decision.Comment, services.Clock.GetUtcNow())],
            };
            using var activity = WeibelTelemetry.Source.StartActivity("approval.decision");
            activity?.SetTag("weibel.approval.approved", decision.Approved);
            if (decision.Approved)
            {
                state = Snapshot(current);
                await context.YieldOutputAsync(new RunOutcome(RunStatus.Approved, current.Rejections, state, Render(state)), cancellationToken);
                return;
            }

            var rejections = current.Rejections + 1;
            activity?.SetTag("weibel.approval.rejections", rejections);
            if (rejections >= services.Configuration.Workflow.MaxRejections)
            {
                state = Snapshot(current with { Rejections = rejections });
                await context.YieldOutputAsync(new RunOutcome(RunStatus.Rejected, rejections, state, null), cancellationToken);
                return;
            }

            // AK-6.2: the author revises with the comment; the fact check starts again with its own round counter.
            var revision = new AuthorRevision(current.Checked.Briefing, [], decision.Comment);
            var (check, step) = await Timed(
                services.Clock, $"factcheck nach Ablehnung {rejections}", () => FactCheck().RunAsync(current.Request, current.Research, current.Travel, revision, cancellationToken));
            state = Snapshot(current with
            {
                Checked = check,
                Rejections = rejections,
                Steps = [.. current.Steps, step],
                FactChecks = [.. current.FactChecks, Summary(rejections, check)],
            });
            await RequestApprovalAsync(context, cancellationToken);
        }

        private async ValueTask RequestApprovalAsync(IWorkflowContext context, CancellationToken cancellationToken)
        {
            var current = state!;
            await context.SendMessageAsync(
                new ApprovalRequest(Render(current), current.Checked.Note.Passed, current.Rejections, services.Configuration.Workflow.MaxRejections),
                cancellationToken: cancellationToken);
        }

        /// <summary>The view for the approval, and after it the content of <c>briefing.md</c>.</summary>
        private string Render(RunState current) =>
            BriefingMarkdown.Render(current.Checked.Briefing, current.Request, services.Sources, current.Checked.Travel, current.Checked.Note);

        /// <summary>The state with the current sources and usage of the budget.</summary>
        private RunState Snapshot(RunState current) =>
            current with { Sources = services.Sources.Snapshot(), Usage = services.Budget.Usage, Agents = services.Budget.Agents };

        private static FactCheckSummary Summary(int rejection, CheckedBriefing check)
        {
            var (references, valid) = Checks.FactCheck.References(check.Briefing);
            return new FactCheckSummary(
                rejection, check.Note, check.Rounds, check.CitationValidityBeforeCleanup, references == 0 ? 1.0 : (double)valid / references);
        }

        private FactCheck FactCheck() => new(
            new AuthorAgent(services.Configuration, services.Sources, services.Budget, services.Backends.Author),
            new ReviewerAgent(services.Configuration, services.Sources, services.Budget, services.Backends.Reviewer),
            services.Sources);

        protected override async ValueTask OnCheckpointingAsync(IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            if (state is not null)
            {
                await context.QueueStateUpdateAsync(StateKey, Snapshot(state), cancellationToken: cancellationToken);
            }
        }

        protected override async ValueTask OnCheckpointRestoredAsync(IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            state = await context.ReadStateAsync<RunState>(StateKey, cancellationToken: cancellationToken);
            if (state is not null)
            {
                services.Sources.Restore(state.Sources);
                services.Budget.Restore(state.Usage, state.Agents);
            }
        }
    }
}
