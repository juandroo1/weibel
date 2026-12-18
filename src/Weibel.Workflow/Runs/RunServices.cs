using System.Diagnostics;

using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Sources;
using Weibel.Core.Travel;

namespace Weibel.Workflow.Runs;

/// <summary>For tests: replaces the LLM backend of a role, e.g. with a fake chat client; null keeps the configured one.</summary>
public sealed record AgentBackends(
    IChatClient? Research = null, IChatClient? Travel = null, IChatClient? Author = null, IChatClient? Reviewer = null, IChatClient? Single = null);

/// <summary>
/// What the executors of one run share: configuration, budget, the sources read and the Perron results of this run,
/// and the MCP tools. When a run continues after approval, research and travel are done: without tools.
/// </summary>
public sealed class RunServices(WeibelConfiguration configuration, RunBudget budget, AgentBackends? backends = null)
{
    public WeibelConfiguration Configuration { get; } = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public RunBudget Budget { get; } = budget ?? throw new ArgumentNullException(nameof(budget));

    public AgentBackends Backends { get; } = backends ?? new AgentBackends();

    public SourceRegistry Sources { get; } = new();

    /// <summary>Variant of a new run (plan.md, section 1); a resumed run keeps the variant it started with.</summary>
    public RunVariant Variant { get; init; } = RunVariant.Workflow;

    /// <summary>Clock for the times in the report (start of steps, approvals).</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    public TravelLog TravelLog { get; } = new();

    public IReadOnlyList<AITool>? ParlamentTools { get; init; }

    public IReadOnlyList<AITool>? PerronTools { get; init; }

    /// <summary>Why Parlament-RAG could not be connected at the start; the run goes on without research (AK-8.3).</summary>
    public string? ParlamentError { get; init; }

    /// <summary>Why Perron could not be connected at the start; the run goes on without travel plan (AK-8.3).</summary>
    public string? PerronError { get; init; }

    /// <summary>
    /// For the eval runner: the state of every version that goes to approval, also in runs that end rejected. Nothing
    /// is written; the output after approval stays as it is.
    /// </summary>
    public Action<RunState>? OnApprovalRequested { get; init; }

    /// <summary>Account that starts the run in the web UI with accounts (spec 004); null otherwise.</summary>
    public string? Owner { get; init; }

    /// <summary>Model of every role chosen by a person (spec 004, AK-4.4); null when the configuration decides.</summary>
    public string? Model { get; init; }

    /// <summary>Where this process works on the run: origin of a new run, and where its decisions are made (spec 002, AK-6.2).</summary>
    public RunSurface Surface { get; init; } = RunSurface.Cli;

    /// <summary>
    /// For a surface that shows the progress (spec 002, AK-2.1, AK-2.2): every step and every booked LLM call. An
    /// exception of the observer never stops the run.
    /// </summary>
    public Action<RunProgress>? OnProgress
    {
        get => onProgress;
        init
        {
            onProgress = value;
            if (value is not null)
            {
                Budget.OnRecorded = usage => Notify(new RunProgress(RunStep.LlmCall, StepState.Completed, 0, 0, usage, Clock.GetUtcNow()));
            }
        }
    }

    private readonly Action<RunProgress>? onProgress;

    /// <summary>Reports a step to <see cref="OnProgress"/>, with the usage so far.</summary>
    public void Report(RunStep step, StepState state, int version = 0, int round = 0)
    {
        if (onProgress is not null)
        {
            Notify(new RunProgress(step, state, version, round, Budget.Usage, Clock.GetUtcNow()));
        }
    }

    private void Notify(RunProgress progress)
    {
        try
        {
            onProgress?.Invoke(progress);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Activity.Current?.AddEvent(new ActivityEvent("progress_observer_failed", tags: new ActivityTagsCollection
            {
                ["exception.type"] = exception.GetType().FullName,
            }));
        }
    }
}
