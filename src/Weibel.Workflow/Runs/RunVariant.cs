using System.Text.Json.Serialization;

namespace Weibel.Workflow.Runs;

/// <summary>
/// The variants of the evals (plan.md, section 1), all with the same frame: intake, deterministic fact check with
/// revision loop, cleanup, approval and output; the same output, model and budget.
/// </summary>
public enum RunVariant
{
    /// <summary>Research, travel, author and reviewer.</summary>
    [JsonStringEnumMemberName("workflow")]
    Workflow,

    /// <summary>Research, travel and author, without reviewer.</summary>
    [JsonStringEnumMemberName("workflow-no-reviewer")]
    WorkflowNoReviewer,

    /// <summary>One agent with every tool of both MCP servers.</summary>
    [JsonStringEnumMemberName("single-agent")]
    SingleAgent,
}

public static class RunVariants
{
    public static string Name(this RunVariant variant) => variant switch
    {
        RunVariant.WorkflowNoReviewer => "workflow-no-reviewer",
        RunVariant.SingleAgent => "single-agent",
        _ => "workflow",
    };

    /// <summary>Reads <c>workflow</c>, <c>workflow-no-reviewer</c> or <c>single-agent</c> (AK-10.1).</summary>
    public static bool TryParse(string? text, out RunVariant variant)
    {
        foreach (var candidate in Enum.GetValues<RunVariant>())
        {
            if (string.Equals(text?.Trim(), candidate.Name(), StringComparison.OrdinalIgnoreCase))
            {
                variant = candidate;
                return true;
            }
        }

        variant = RunVariant.Workflow;
        return false;
    }
}
