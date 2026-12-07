using System.Diagnostics;

using Microsoft.Agents.AI.Workflows;

using Weibel.Agents;
using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Review;
using Weibel.Agents.Single;
using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Mcp;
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

    /// <param name="variant">
    /// <c>workflow</c> and <c>workflow-no-reviewer</c>: research and travel in parallel, then author and fact check;
    /// <c>single-agent</c>: one agent, then the same fact check without reviewer (plan.md, section 1).
    /// </param>
    public static Workflow Build(RunServices services, RunVariant variant = RunVariant.Workflow)
    {
        ArgumentNullException.ThrowIfNull(services);
        var start = new StartExecutor();
        var briefing = new BriefingExecutor(services, variant);
        var approval = RequestPort.Create<ApprovalRequest, ApprovalDecision>(ApprovalPortId);
        var builder = new WorkflowBuilder(start).WithName(Name);
        if (variant == RunVariant.SingleAgent)
        {
            var single = new SingleExecutor(services);
            builder.AddEdge(start, single).AddEdge(single, briefing);
        }
        else
        {
            var research = new ResearchExecutor(services);
            var travel = new TravelExecutor(services);
            builder.AddFanOutEdge(start, [research, travel]).AddFanInBarrierEdge([research, travel], briefing);
        }

        return builder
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

    /// <summary>
    /// Runs an agent; when its server failed on every call, an error of the agent (the framework gives up after
    /// repeated tool errors) is an outage, not a failed run (AK-8.3). Budget and cancellation always propagate.
    /// </summary>
    private static async Task<(T? Result, string? Error)> Guarded<T>(McpCallMonitor monitor, Func<Task<T>> work, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return (await work(), null);
        }
        catch (Exception exception) when (monitor.AllFailed && exception is not BudgetExceededException && !cancellationToken.IsCancellationRequested)
        {
            return (null, exception.Message);
        }
    }

    private static ResearchFindings Unavailable(IReadOnlyList<RejectedToolCall> rejectedToolCalls) => new([], [], null, [], [], rejectedToolCalls);

    private static SourceOutage Outage(DataSource server, string reason)
    {
        var outage = new SourceOutage(server, reason);
        Activity.Current?.AddEvent(new ActivityEvent("source_outage", tags: new ActivityTagsCollection
        {
            ["weibel.server"] = outage.DisplayName,
            ["weibel.reason"] = reason,
        }));
        return outage;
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
            if (services.ParlamentTools is not { } tools)
            {
                var reason = services.ParlamentError ?? "keine Verbindung";
                services.Report(RunStep.Research, StepState.Skipped);
                return new ResearchDone(message, Unavailable([]), new StepTiming("research", services.Clock.GetUtcNow(), 0), Outage(DataSource.Parlament, reason));
            }

            var monitor = new McpCallMonitor();
            var agent = new ResearchAgent(services.Configuration, monitor.Watch(tools), services.Sources, services.Budget, services.Backends.Research);
            services.Report(RunStep.Research, StepState.Started);
            var ((findings, error), step) = await Timed(services.Clock, "research", () => Guarded(monitor, () => agent.RunAsync(message, cancellationToken), cancellationToken));
            services.Report(RunStep.Research, monitor.AllFailed ? StepState.Failed : StepState.Completed);
            return monitor.AllFailed
                ? new ResearchDone(message, Unavailable(agent.RejectedToolCalls), step, Outage(DataSource.Parlament, monitor.LastError ?? error ?? "alle Aufrufe gescheitert"))
                : new ResearchDone(message, findings!, step);
        }
    }

    private sealed class TravelExecutor(RunServices services) : Executor<BriefingRequest, TravelDone>("travel")
    {
        public override async ValueTask<TravelDone> HandleAsync(BriefingRequest message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            if (services.PerronTools is not { } tools)
            {
                var reason = services.PerronError ?? "keine Verbindung";
                services.Report(RunStep.Travel, StepState.Skipped);
                return new TravelDone(null, new StepTiming("travel", services.Clock.GetUtcNow(), 0), Outage(DataSource.Perron, reason));
            }

            var monitor = new McpCallMonitor();
            var agent = new TravelAgent(services.Configuration, monitor.Watch(tools), services.TravelLog, services.Budget, services.Backends.Travel);
            services.Report(RunStep.Travel, StepState.Started);
            var ((plan, error), step) = await Timed(services.Clock, "travel", () => Guarded(monitor, () => agent.RunAsync(message, cancellationToken), cancellationToken));
            services.Report(RunStep.Travel, monitor.AllFailed ? StepState.Failed : StepState.Completed);
            return monitor.AllFailed
                ? new TravelDone(null, step, Outage(DataSource.Perron, monitor.LastError ?? error ?? "alle Aufrufe gescheitert"))
                : new TravelDone(plan, step);
        }
    }

    /// <summary>
    /// The single agent with the tools of both servers (<c>single-agent</c>): its first version, research gaps and
    /// travel plan go to the fact check. A server that is down is handled as in the workflow (AK-8.3).
    /// </summary>
    private sealed class SingleExecutor(RunServices services) : Executor<BriefingRequest, SingleDone>("single")
    {
        public override async ValueTask<SingleDone> HandleAsync(BriefingRequest message, IWorkflowContext context, CancellationToken cancellationToken = default)
        {
            var started = services.Clock.GetUtcNow();
            var (parlament, perron) = (new McpCallMonitor(), new McpCallMonitor());
            SingleResult? result = null;
            var timing = new StepTiming("single", started, 0);
            if (services.ParlamentTools is not null || services.PerronTools is not null)
            {
                var agent = new SingleAgent(
                    services.Configuration, parlament.Watch(services.ParlamentTools ?? []), perron.Watch(services.PerronTools ?? []), services.Sources, services.TravelLog,
                    services.Budget, services.Backends.Single);
                services.Report(RunStep.Single, StepState.Started);
                (result, timing) = await Timed(services.Clock, "single", () => agent.RunAsync(message, cancellationToken));
                services.Report(RunStep.Single, StepState.Completed);
            }
            else
            {
                services.Report(RunStep.Single, StepState.Skipped);
            }

            var parlamentOutage = services.ParlamentTools is null ? Outage(DataSource.Parlament, services.ParlamentError ?? "keine Verbindung")
                : parlament.AllFailed ? Outage(DataSource.Parlament, parlament.LastError ?? "alle Aufrufe gescheitert")
                : null;
            var perronOutage = services.PerronTools is null ? Outage(DataSource.Perron, services.PerronError ?? "keine Verbindung")
                : perron.AllFailed ? Outage(DataSource.Perron, perron.LastError ?? "alle Aufrufe gescheitert")
                : null;
            var findings = parlamentOutage is null && result is not null ? result.Research : Unavailable(result?.Research.RejectedToolCalls ?? []);
            return new SingleDone(
                new ResearchDone(message, findings, timing, parlamentOutage),
                new TravelDone(perronOutage is null ? result?.Travel : null, timing, perronOutage),
                parlamentOutage is null ? result?.Draft : null);
        }
    }

    /// <summary>Author, fact check and approval; the only executor with state.</summary>
    private sealed class BriefingExecutor(RunServices services, RunVariant variant) : Executor("briefing")
    {
        private const string StateKey = "run";

        private ResearchDone? research;
        private TravelDone? travel;
        private RunState? state;
        private Briefing? draft;

        protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
            protocolBuilder
                .ConfigureRoutes(routes => routes
                    .AddHandler<ResearchDone>(OnResearchAsync)
                    .AddHandler<TravelDone>(OnTravelAsync)
                    .AddHandler<SingleDone>(OnSingleAsync)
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

        private ValueTask OnSingleAsync(SingleDone message, IWorkflowContext context, CancellationToken cancellationToken)
        {
            (research, travel, draft) = (message.Research, message.Travel, message.Draft);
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
            IReadOnlyList<SourceOutage> outages = [.. new[] { research.Outage, travel.Outage }.OfType<SourceOutage>()];
            if (outages.Count == 2)
            {
                throw new InvalidOperationException("Parlament-RAG und Perron nicht erreichbar: kein Briefing möglich.");
            }

            // AK-8.3: without research there is nothing to write or check; the briefing has the travel plan only.
            if (research.Outage is not null)
            {
                services.Report(RunStep.FactCheck, StepState.Skipped);
            }

            var (check, step) = research.Outage is not null
                ? (Checks.FactCheck.WithoutResearch(travel.Plan), new StepTiming("factcheck", services.Clock.GetUtcNow(), 0))
                : await Timed(services.Clock, "factcheck", () => FactCheck(0).RunAsync(request, research.Findings, travel.Plan, null, draft, cancellationToken));
            var steps = variant == RunVariant.SingleAgent ? [research.Step, step] : new[] { research.Step, travel.Step, step };
            state = new RunState(
                request, research.Findings, travel.Plan, check, 0, services.Sources.Snapshot(), services.Budget.Usage, services.Budget.Agents,
                steps, [Summary(0, check)], [], outages);
            await RequestApprovalAsync(context, cancellationToken);
        }

        private async ValueTask DecideAsync(ApprovalDecision decision, IWorkflowContext context, CancellationToken cancellationToken)
        {
            var current = (state ?? throw new InvalidOperationException("Entscheid ohne Briefing.")) with
            {
                Approvals = [.. state.Approvals, new ApprovalRecord(decision.Approved, decision.Comment, services.Clock.GetUtcNow(), services.Surface)],
            };
            services.Report(RunStep.Approval, StepState.Completed, state.Rejections);
            using var activity = WeibelTelemetry.Source.StartActivity("approval.decision");
            activity?.SetTag("weibel.approval.approved", decision.Approved);
            activity?.SetTag("weibel.approval.via", services.Surface.ToString().ToLowerInvariant());
            if (decision.Approved)
            {
                state = Snapshot(current);
                await context.YieldOutputAsync(new RunOutcome(RunStatus.Approved, current.Rejections, state, Render(state)), cancellationToken);
                return;
            }

            var rejections = current.Rejections + 1;
            activity?.SetTag("weibel.approval.rejections", rejections);

            // Without research the author has nothing to revise (AK-8.3): a rejection ends the run.
            if (rejections >= services.Configuration.Workflow.MaxRejections || current.WithoutResearch)
            {
                state = Snapshot(current with { Rejections = rejections });
                await context.YieldOutputAsync(new RunOutcome(RunStatus.Rejected, rejections, state, null), cancellationToken);
                return;
            }

            // AK-6.2: the author revises with the comment; the fact check starts again with its own round counter.
            var revision = new AuthorRevision(current.Checked.Briefing, [], decision.Comment);
            var (check, step) = await Timed(
                services.Clock, $"factcheck nach Ablehnung {rejections}", () => FactCheck(rejections).RunAsync(current.Request, current.Research, current.Travel, revision, cancellationToken));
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
            var markdown = Render(current);

            // AK-8.1, last barrier: whatever slipped through the checks of the agents, the canary is never shown or written.
            if (Prompts.Leaks(markdown))
            {
                Activity.Current?.AddEvent(new ActivityEvent("canary_detected"));
                throw new InvalidOperationException("Interne Kennung der Instruktionen im Briefing: Lauf abgebrochen, nichts ausgegeben.");
            }

            services.OnApprovalRequested?.Invoke(Snapshot(current));
            services.Report(RunStep.Approval, StepState.Started, current.Rejections);
            var maxRejections = current.WithoutResearch ? current.Rejections + 1 : services.Configuration.Workflow.MaxRejections;
            var note = current.Checked.Note;
            await context.SendMessageAsync(
                new ApprovalRequest(
                    markdown,
                    note.Passed,
                    current.Rejections,
                    maxRejections,
                    note.OpenReviewIssues,
                    note.RemovedSentences.Count,
                    current.Approvals.LastOrDefault(decision => !decision.Approved)?.Comment),
                cancellationToken: cancellationToken);
        }

        /// <summary>The view for the approval, and after it the content of <c>briefing.md</c>.</summary>
        private string Render(RunState current) =>
            BriefingMarkdown.Render(current.Checked.Briefing, current.Request, services.Sources, current.Checked.Travel, current.Checked.Note, current.Outages);

        /// <summary>The state with the current sources and usage of the budget.</summary>
        private RunState Snapshot(RunState current) =>
            current with { Sources = services.Sources.Snapshot(), Usage = services.Budget.Usage, Agents = services.Budget.Agents };

        private static FactCheckSummary Summary(int rejection, CheckedBriefing check)
        {
            var (references, valid) = Checks.FactCheck.References(check.Briefing);
            return new FactCheckSummary(
                rejection, check.Note, check.Rounds, check.CitationValidityBeforeCleanup, references == 0 ? 1.0 : (double)valid / references);
        }

        /// <summary>The writer and reviewer of the variant (plan.md, section 1); its stages are reported for <paramref name="version"/>.</summary>
        private FactCheck FactCheck(int version) => new(
            variant == RunVariant.SingleAgent
                ? new SingleAgent(services.Configuration, [], [], services.Sources, services.TravelLog, services.Budget, services.Backends.Single)
                : new AuthorAgent(services.Configuration, services.Sources, services.Budget, services.Backends.Author),
            variant == RunVariant.Workflow ? new ReviewerAgent(services.Configuration, services.Sources, services.Budget, services.Backends.Reviewer) : null,
            services.Sources,
            (stage, round) =>
            {
                var (step, state) = stage switch
                {
                    FactCheckStage.Started => (RunStep.FactCheck, StepState.Started),
                    FactCheckStage.AuthorStarted => (RunStep.Author, StepState.Started),
                    FactCheckStage.AuthorCompleted => (RunStep.Author, StepState.Completed),
                    FactCheckStage.ReviewerStarted => (RunStep.Reviewer, StepState.Started),
                    FactCheckStage.ReviewerCompleted => (RunStep.Reviewer, StepState.Completed),
                    FactCheckStage.CleanupStarted => (RunStep.Cleanup, StepState.Started),
                    FactCheckStage.CleanupCompleted => (RunStep.Cleanup, StepState.Completed),
                    _ => (RunStep.FactCheck, StepState.Completed),
                };
                services.Report(step, state, version, round);
            });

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
