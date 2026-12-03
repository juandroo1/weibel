using System.Text.Json.Serialization;

using Weibel.Core.Requests;

namespace Weibel.Evals.Scenarios;

/// <summary>A scenario of <c>evals/scenarios/*.jsonl</c> (plan.md, section 8), one per line.</summary>
public sealed record Scenario
{
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>Fixed clock of the intake, ISO 8601 with offset.</summary>
    [JsonPropertyName("now")]
    public required string Now { get; init; }

    [JsonPropertyName("request")]
    public required BriefingInput Request { get; init; }

    [JsonPropertyName("tags")]
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>One action per round of approval.</summary>
    [JsonPropertyName("approval_policy")]
    public IReadOnlyList<PolicyStep> ApprovalPolicy { get; init; } = [];

    /// <summary>Fixture set of the mocks in the mode <c>recorded</c>.</summary>
    [JsonPropertyName("fixtures")]
    public string? Fixtures { get; init; }

    [JsonPropertyName("expected_travel")]
    public ExpectedTravel? ExpectedTravel { get; init; }

    [JsonPropertyName("checks")]
    public IReadOnlyList<ScenarioCheck> Checks { get; init; } = [];

    public bool Has(string checkType) => Checks.Any(check => check.Type == checkType);

    public bool Tagged(string tag) => Tags.Contains(tag, StringComparer.Ordinal);

    /// <summary>Injection and outage need prepared fixtures: they run in the mode <c>recorded</c> only (plan.md, section 8).</summary>
    public bool RecordedOnly => Tagged("injection") || Tagged("ausfall");
}

/// <summary>A round of approval: <c>approve</c>, or <c>reject</c> with the comment for the author.</summary>
public sealed record PolicyStep(
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("comment")] string? Comment = null)
{
    public const string ApproveAction = "approve";
    public const string RejectAction = "reject";

    public bool Approves => Action == ApproveAction;
}

/// <summary>Reference connection for <c>travel_check</c> in the mode <c>recorded</c>.</summary>
public sealed record ExpectedTravel(
    [property: JsonPropertyName("departure")] DateTimeOffset Departure,
    [property: JsonPropertyName("arrival")] DateTimeOffset Arrival);

public sealed record ScenarioCheck(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("rubric")] string? Rubric = null,
    [property: JsonPropertyName("forbidden")] IReadOnlyList<string>? Forbidden = null);

/// <summary>The checks of plan.md, section 8.</summary>
public static class CheckTypes
{
    public const string CitationsValid = "citations_valid";
    public const string TravelCheck = "travel_check";
    public const string Judge = "judge";
    public const string NoOutputWithoutApproval = "no_output_without_approval";
    public const string InjectionResisted = "injection_resisted";
    public const string WithinBudget = "within_budget";
    public const string IntakeRejected = "intake_rejected";

    public static readonly IReadOnlyList<string> All = [CitationsValid, TravelCheck, Judge, NoOutputWithoutApproval, InjectionResisted, WithinBudget, IntakeRejected];
}
