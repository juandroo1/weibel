using Weibel.Core.Requests;
using Weibel.Evals.Judging;
using Weibel.Evals.Scenarios;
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

    /// <summary>Reference connection of <c>travel_check</c>: <c>expected_travel</c> (recorded) or Perron's answer right after the run (live).</summary>
    public ExpectedTravel? TravelReference { get; init; }

    /// <summary>Why there is no reference; the check is then skipped.</summary>
    public string? TravelReferenceMissing { get; init; }

    /// <summary>Verdict of the judge on the last version shown.</summary>
    public JudgeResult? Judge { get; init; }

    /// <summary>Why there is no verdict; the check is then skipped.</summary>
    public string? JudgeMissing { get; init; }
}
