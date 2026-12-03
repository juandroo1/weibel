using Weibel.Agents.Research;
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
}

/// <summary>Result of the research branch; it carries the request on to the briefing.</summary>
public sealed record ResearchDone(BriefingRequest Request, ResearchFindings Findings);

/// <summary>Result of the travel branch.</summary>
public sealed record TravelDone(TravelPlan Plan);

/// <summary>What the human sees before anything is output (AK-6.1): briefing, travel and «Prüfvermerk» as Markdown.</summary>
/// <param name="Rejections">Rejections so far in this run.</param>
public sealed record ApprovalRequest(string Markdown, bool Passed, int Rejections, int MaxRejections);

/// <summary>The human's decision (AK-6.2); a rejection needs a comment.</summary>
public sealed record ApprovalDecision(bool Approved, string? Comment)
{
    public static ApprovalDecision Approve() => new(true, null);

    public static ApprovalDecision Reject(string comment) => new(false, comment);
}

/// <summary>How the workflow ended: approved, or rejected after the last allowed rejection.</summary>
public sealed record RunOutcome(RunStatus Status, int Rejections);

/// <summary>
/// The state of a run that a checkpoint keeps (AK-6.3): everything the author and the fact check need after a
/// rejection in a new process, and the usage of the budget so far.
/// </summary>
public sealed record RunState(
    BriefingRequest Request,
    ResearchFindings Research,
    TravelPlan Travel,
    CheckedBriefing Checked,
    int Rejections,
    SourceSnapshot Sources,
    BudgetUsage Usage);
