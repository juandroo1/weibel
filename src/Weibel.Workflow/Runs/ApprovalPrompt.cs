namespace Weibel.Workflow.Runs;

/// <summary>What the human answers at the approval (AK-6.4); <see cref="Later"/> leaves the run waiting.</summary>
public sealed record ApprovalChoice(ApprovalDecision? Decision)
{
    public static ApprovalChoice Later { get; } = new((ApprovalDecision?)null);

    public static ApprovalChoice Approve { get; } = new(ApprovalDecision.Approve());

    public static ApprovalChoice Reject(string comment) => new(ApprovalDecision.Reject(comment));
}

/// <summary>Asks for the approval: in the terminal, from a command-line option, or from a script in tests.</summary>
public interface IApprovalPrompt
{
    ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken);
}

/// <summary>Never asks: the run waits (<c>--no-wait</c>, no terminal).</summary>
public sealed class NoApprovalPrompt : IApprovalPrompt
{
    public static NoApprovalPrompt Instance { get; } = new();

    public ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(ApprovalChoice.Later);
}

/// <summary>A decision given in advance (<c>resume --approve</c> or <c>--reject</c>): used once, then the run waits.</summary>
public sealed class GivenApproval(ApprovalDecision decision) : IApprovalPrompt
{
    private ApprovalDecision? pending = decision ?? throw new ArgumentNullException(nameof(decision));

    public ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken)
    {
        var choice = pending is null ? ApprovalChoice.Later : new ApprovalChoice(pending);
        pending = null;
        return ValueTask.FromResult(choice);
    }
}
