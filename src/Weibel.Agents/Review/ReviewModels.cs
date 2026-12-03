using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Weibel.Agents.Review;

/// <summary>What the reviewer answers (structured output, AK-5.2).</summary>
[Description("Mängelliste")]
public sealed record ReviewAnswer(
    [property: JsonPropertyName("issues"), Description("Ein Eintrag pro Mangel; leer, wenn alle Sätze gestützt sind")] IReadOnlyList<ReviewIssueAnswer> Issues);

[Description("Ein Mangel")]
public sealed record ReviewIssueAnswer(
    [property: JsonPropertyName("sentence"), Description("ID des Satzes, z. B. S3")] string Sentence,
    [property: JsonPropertyName("problem"), Description("Was nicht stimmt und was die Quelle stattdessen sagt")] string Problem,
    [property: JsonPropertyName("severity"), Description("major: falsch oder nicht belegt; minor: ungenau")] string Severity);

public enum ReviewSeverity
{
    Major,
    Minor,
}

/// <summary>A defect the reviewer found in one sentence.</summary>
public sealed record ReviewIssue(string SentenceId, string Sentence, string Problem, ReviewSeverity Severity)
{
    /// <summary>The defect as the author receives it.</summary>
    public string Message => $"{SentenceId} «{Sentence}»: {Problem} ({(Severity == ReviewSeverity.Major ? "schwer" : "leicht")})";
}

/// <summary>Checked result of the reviewer (plan.md, section 4: <c>Review</c>).</summary>
/// <param name="DroppedIssues">Issues for sentence ids the briefing does not have, or without a problem.</param>
public sealed record Review(IReadOnlyList<ReviewIssue> Issues, IReadOnlyList<string> DroppedIssues);
