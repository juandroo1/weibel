using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Review;
using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Workflow.Checks;

namespace Weibel.Workflow.Runs;

/// <summary>Status of a run in <c>weibel runs</c> (plan.md, section 5).</summary>
public enum RunStatus
{
    Running,
    AwaitingApproval,
    Approved,
    Rejected,
    BudgetExceeded,
    Failed,

    /// <summary>Ended by its cancellation token (spec 002, AK-2.4); not continued.</summary>
    Cancelled,
}

/// <summary>A step of the workflow with its start and machine time (run-report.json, AK-7.1).</summary>
public sealed record StepTiming(string Name, DateTimeOffset StartedAt, double DurationSeconds);

/// <summary>Result of the research branch; it carries the request on to the briefing.</summary>
/// <param name="Outage">Parlament-RAG was not reachable (AK-8.3); the findings are then empty.</param>
public sealed record ResearchDone(BriefingRequest Request, ResearchFindings Findings, StepTiming Step, SourceOutage? Outage = null);

/// <summary>Result of the travel branch.</summary>
/// <param name="Plan">Null when Perron was not reachable (<paramref name="Outage"/>, AK-8.3).</param>
public sealed record TravelDone(TravelPlan? Plan, StepTiming Step, SourceOutage? Outage = null);

/// <summary>Result of the single agent (<c>single-agent</c>): both branches at once, with its first version.</summary>
/// <param name="Draft">Null when Parlament-RAG was down or the agent wrote nothing.</param>
public sealed record SingleDone(ResearchDone Research, TravelDone Travel, Briefing? Draft);

/// <summary>The MCP servers Weibel reads from.</summary>
public enum DataSource
{
    Parlament,
    Perron,
}

/// <summary>An MCP server that was not reachable in this run (AK-8.3): at the start, or every call failed.</summary>
public sealed record SourceOutage(DataSource Server, string Reason)
{
    public string DisplayName => Server == DataSource.Parlament ? "Parlament-RAG" : "Perron";
}

/// <summary>One fact check of a version of the briefing: the first, or the one after rejection <paramref name="Rejection"/>.</summary>
/// <param name="CitationValidityAfterCleanup">Share of valid source references in the cleaned briefing.</param>
public sealed record FactCheckSummary(
    int Rejection,
    FactCheckNote Note,
    IReadOnlyList<FactCheckRound> Rounds,
    double CitationValidityBeforeCleanup,
    double CitationValidityAfterCleanup);

/// <summary>A decision of the human, with its time and where it was made (spec 002, AK-6.2).</summary>
public sealed record ApprovalRecord(bool Approved, string? Comment, DateTimeOffset At, RunSurface Via = RunSurface.Cli);

/// <summary>What the human sees before anything is output (AK-6.1): briefing, travel and «Prüfvermerk» as Markdown.</summary>
/// <param name="Rejections">Rejections so far in this run.</param>
/// <param name="OpenReviewIssues">Defects the reviewer left open in the text (AK-5.4), for marking them (spec 002, AK-3.2).</param>
/// <param name="RemovedSentences">Sentences the cleanup removed (AK-5.4).</param>
/// <param name="LastRejectionComment">The comment of the last rejection, which this version answers (spec 002, task 2.2).</param>
public sealed record ApprovalRequest(
    string Markdown,
    bool Passed,
    int Rejections,
    int MaxRejections,
    IReadOnlyList<ReviewIssue>? OpenReviewIssues = null,
    int RemovedSentences = 0,
    string? LastRejectionComment = null);

/// <summary>The human's decision (AK-6.2); a rejection needs a comment.</summary>
public sealed record ApprovalDecision(bool Approved, string? Comment)
{
    public static ApprovalDecision Approve() => new(true, null);

    public static ApprovalDecision Reject(string comment) => new(false, comment);
}

/// <summary>
/// How the workflow ended: approved, or rejected after the last allowed rejection. With the approval it carries the
/// state and the approved Markdown, from which the host writes the output (AK-7.1); nothing is written before.
/// </summary>
public sealed record RunOutcome(RunStatus Status, int Rejections, RunState State, string? Markdown);

/// <summary>
/// The state of a run that a checkpoint keeps (AK-6.3): everything the author and the fact check need after a
/// rejection in a new process, and the usage of the budget so far.
/// </summary>
public sealed record RunState(
    BriefingRequest Request,
    ResearchFindings Research,
    TravelPlan? Travel,
    CheckedBriefing Checked,
    int Rejections,
    SourceSnapshot Sources,
    BudgetUsage Usage,
    IReadOnlyList<AgentUsage> Agents,
    IReadOnlyList<StepTiming> Steps,
    IReadOnlyList<FactCheckSummary> FactChecks,
    IReadOnlyList<ApprovalRecord> Approvals,
    IReadOnlyList<SourceOutage>? Outages = null)
{
    /// <summary>Parlament-RAG failed: the briefing has the travel plan only, without fact check (AK-8.3).</summary>
    public bool WithoutResearch => Outages?.Any(outage => outage.Server == DataSource.Parlament) == true;
}
