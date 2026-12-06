using Weibel.Core.Budget;

namespace Weibel.Workflow.Runs;

/// <summary>Where a run was started or decided (spec 002, AK-6.2).</summary>
public enum RunSurface
{
    Cli,
    Web,
    Eval,
}

/// <summary>A step of a run as a surface shows it (spec 002, AK-2.1).</summary>
public enum RunStep
{
    Research,
    Travel,

    /// <summary>The single agent of the variant <c>single-agent</c>: research and travel at once.</summary>
    Single,

    /// <summary>The fact check of one version, from the first draft to the cleanup.</summary>
    FactCheck,

    /// <summary>The author writes a version (round 0) or revises it (round 1 and 2).</summary>
    Author,
    Reviewer,
    Cleanup,
    Approval,
    Output,

    /// <summary>A booked LLM call; it only carries the usage so far (spec 002, AK-2.2).</summary>
    LlmCall,
}

public enum StepState
{
    Started,
    Completed,

    /// <summary>The step does not run, e.g. research without Parlament-RAG (AK-8.3 of spec 001).</summary>
    Skipped,
    Failed,
}

/// <summary>A progress message of a run, with the usage of the budget at that moment.</summary>
/// <param name="Version">Rejections before this version of the briefing (0: first version).</param>
/// <param name="Round">Revision round of the fact check (0: first draft of the version).</param>
public sealed record RunProgress(RunStep Step, StepState State, int Version, int Round, BudgetUsage Usage, DateTimeOffset At);
