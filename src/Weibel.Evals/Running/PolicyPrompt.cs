using Weibel.Core.Requests;
using Weibel.Evals.Scenarios;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Running;

/// <summary>
/// The approval of a scenario (AK-10.1): answers each round with the next step of the policy. Records every version
/// shown and whether an output file already existed when it was asked (AK-6.1). After the last step the run waits.
/// </summary>
public sealed class PolicyPrompt(IReadOnlyList<PolicyStep> policy, RunStore store) : IApprovalPrompt
{
    private int next;

    /// <summary>The Markdown of every version that came to approval, in order.</summary>
    public List<string> Versions { get; } = [];

    public bool OutputBeforeApproval { get; private set; }

    /// <summary>The run asked once more than the policy has steps.</summary>
    public bool Exhausted { get; private set; }

    public ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Versions.Add(request.Markdown);
        if (RunId.TryParse(runId, out var id) && HasOutput(store, id))
        {
            OutputBeforeApproval = true;
        }

        if (next >= policy.Count)
        {
            Exhausted = true;
            return ValueTask.FromResult(ApprovalChoice.Later);
        }

        var step = policy[next++];
        return ValueTask.FromResult(step.Approves ? ApprovalChoice.Approve : ApprovalChoice.Reject(step.Comment ?? ""));
    }

    public static bool HasOutput(RunStore store, RunId runId)
    {
        ArgumentNullException.ThrowIfNull(store);
        var directory = store.RunDirectory(runId);
        return new[] { RunOutput.BriefingFile, RunOutput.CalendarFile, RunOutput.ReportFile }.Any(file => File.Exists(Path.Combine(directory, file)));
    }
}
