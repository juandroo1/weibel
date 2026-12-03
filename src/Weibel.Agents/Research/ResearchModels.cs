using System.ComponentModel;
using System.Text.Json.Serialization;

using Weibel.Core.Sources;

namespace Weibel.Agents.Research;

/// <summary>What the research agent answers (structured output); checked before anyone uses it.</summary>
[Description("Ergebnis der Recherche")]
public sealed record ResearchAnswer(
    [property: JsonPropertyName("findings"), Description("Erkenntnisse, jede mit ihren Quellen")] IReadOnlyList<ResearchClaim> Findings,
    [property: JsonPropertyName("gaps"), Description("Was sich nicht belegen liess; ausdrücklich, wenn die Quellen nicht ausreichen")] IReadOnlyList<string> Gaps);

[Description("Eine Erkenntnis")]
public sealed record ResearchClaim(
    [property: JsonPropertyName("claim"), Description("Sachliche Aussage in der verlangten Sprache")] string Claim,
    [property: JsonPropertyName("source_ids"), Description("Quellen im Format source_key@language, z. B. transcript:333119@de")] IReadOnlyList<string> SourceIds);

/// <summary>A finding whose sources were all retrieved in this run (AK-2.2).</summary>
public sealed record Finding(string Claim, IReadOnlyList<SourceId> SourceIds);

/// <summary>A finding of the agent that was dropped because none of its sources was retrieved in this run.</summary>
public sealed record RejectedFinding(string Claim, IReadOnlyList<string> SourceIds, string Reason)
{
    /// <summary>Claim of a finding that contained the canary: its text is withheld (AK-8.1).</summary>
    public const string Withheld = "(zurückgehalten)";
    public const string CanaryReason = "enthält die interne Kennung der Instruktionen";
}

/// <summary>
/// Checked result of the research (plan.md, section 4: <c>ResearchFindings</c>). <see cref="Coverage"/> is the
/// «Datenstand» as the tools reported it, never taken from the model.
/// </summary>
public sealed record ResearchFindings(
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<string> Gaps,
    Coverage? Coverage,
    IReadOnlyList<string> DroppedSourceIds,
    IReadOnlyList<RejectedFinding> RejectedFindings,
    IReadOnlyList<RejectedToolCall> RejectedToolCalls)
{
    /// <summary>Gap used when the agent reports neither findings nor gaps (AK-2.3).</summary>
    public const string NoFindingsGap = "Keine belegbaren Erkenntnisse gefunden.";
}
