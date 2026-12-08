using Weibel.Workflow.Runs;

namespace Weibel.Web.Runs;

/// <summary>
/// Names of the statuses in the web UI after the glossary (plan.md of spec 003, section 4). The CLI, run.json and the
/// values of the filter in the address keep theirs (<see cref="RunStatusText"/>, AK-5.3).
/// </summary>
public static class WebStatusText
{
    public const string Interrupted = "unterbrochen";

    public static string Of(RunStatus status) => status switch
    {
        RunStatus.Running => "in Arbeit",
        RunStatus.AwaitingApproval => "wartet auf dich",
        _ => RunStatusText.German(status),
    };
}
