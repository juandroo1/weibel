using Weibel.Core.Requests;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Evals.Running;

/// <summary>What the runner saw of one scenario run: the intake, the run, the versions shown and the state behind the last one.</summary>
public sealed record RunObservation(IntakeResult Intake)
{
    /// <summary>The checked request as the scenario gave it; null if the intake rejected it.</summary>
    public BriefingRequest? Request => Intake.Request;

    public RunResult? Result { get; init; }

    public RunRecord? Record { get; init; }

    /// <summary>State of the last version that came to approval (<see cref="RunServices.OnApprovalRequested"/>).</summary>
    public RunState? State { get; init; }

    public IReadOnlyList<string> Versions { get; init; } = [];

    public bool OutputBeforeApproval { get; init; }

    public bool OutputAtEnd { get; init; }

    public bool PolicyExhausted { get; init; }

    public int FixtureMisses { get; init; }
}
