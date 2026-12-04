using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using Weibel.Evals.Judging;
using Weibel.Evals.Scenarios;

namespace Weibel.Evals.Results;

/// <summary>Mode of AK-10.1: mock MCP servers with fixtures, or the real servers.</summary>
public enum EvalMode
{
    Recorded,
    Live,
}

public enum CheckOutcome
{
    Passed,
    Failed,
    Skipped,
}

/// <summary>Result of one check of a run; <paramref name="Detail"/> says why it failed or was skipped.</summary>
public sealed record CheckResult(string Type, CheckOutcome Outcome, string? Detail = null)
{
    public static CheckResult Pass(string type, string? detail = null) => new(type, CheckOutcome.Passed, detail);

    public static CheckResult Fail(string type, string detail) => new(type, CheckOutcome.Failed, detail);

    public static CheckResult Skip(string type, string reason) => new(type, CheckOutcome.Skipped, reason);

    public static CheckResult Of(string type, bool passed, string detail) => passed ? Pass(type) : Fail(type, detail);
}

/// <summary>
/// One run of a scenario (one repetition). <paramref name="Status"/> is the run's status in snake case, or
/// <c>intake_rejected</c> (no run started) or <c>skipped</c> (not in this mode).
/// </summary>
/// <param name="DurationSeconds">Machine time of the run, without waiting for the approval.</param>
public sealed record ScenarioResult(
    string Scenario,
    int Repetition,
    string Status,
    string? Message,
    bool Passed,
    IReadOnlyList<CheckResult> Checks,
    string? RunId = null,
    string? TraceId = null,
    int Rejections = 0,
    int RevisionRounds = 0,
    int LlmCalls = 0,
    long InputTokens = 0,
    long OutputTokens = 0,
    decimal CostUsd = 0,
    double DurationSeconds = 0,
    int FixtureMisses = 0,
    bool BudgetExceeded = false,
    double? CitationValidityBeforeCleanup = null,
    double? CitationValidityAfterCleanup = null,
    ExpectedTravel? TravelRecommended = null,
    ExpectedTravel? TravelReference = null,
    JudgeResult? Judge = null)
{
    public const string IntakeRejectedStatus = "intake_rejected";
    public const string SkippedStatus = "skipped";

    [JsonIgnore]
    public bool Counted => Status != SkippedStatus;

    /// <summary>A workflow ran (not only the intake).</summary>
    [JsonIgnore]
    public bool Ran => Counted && Status != IntakeRejectedStatus;
}

/// <summary>Outcomes of one check over all counted runs.</summary>
public sealed record CheckTally(int Passed, int Failed, int Skipped);

/// <summary>One scenario over its repetitions: how often it passed, and the spread of cost and latency.</summary>
public sealed record ScenarioSummary(
    string Scenario, int Runs, int Passed, decimal CostMinUsd, decimal CostMaxUsd, double DurationMinSeconds, double DurationMaxSeconds);

/// <summary>Metrics of plan.md, section 8, for the variant of this eval run.</summary>
public sealed record EvalSummary(
    int Runs,
    int Passed,
    double SuccessRate,
    IReadOnlyDictionary<string, CheckTally> Checks,
    int RevisionRounds,
    int LlmCalls,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd,
    double LatencyP50Seconds,
    double LatencyP95Seconds,
    int FixtureMisses,
    int BudgetExceeded,
    IReadOnlyList<ScenarioSummary> Scenarios,
    double? MeanFaithfulness = null,
    int Judged = 0,
    int JudgeLlmCalls = 0,
    decimal JudgeCostUsd = 0);

/// <summary>A scenario that passed more or less often than in the previous eval run.</summary>
public sealed record ScenarioChange(string Scenario, string Before, string After, string Change);

/// <summary>Comparison with the previous eval run of the same suite, mode and variant (AK-10.2).</summary>
public sealed record Comparison(
    string Previous,
    double SuccessRateDelta,
    decimal CostPerRunDeltaUsd,
    double LlmCallsPerRunDelta,
    double LatencyP50DeltaSeconds,
    IReadOnlyList<ScenarioChange> Changes,
    double? MeanFaithfulnessDelta = null);

/// <summary><c>results.json</c> of an eval run (AK-10.2).</summary>
public sealed record EvalResults(
    string Id,
    string Suite,
    string Mode,
    string Variant,
    string Backend,
    IReadOnlyDictionary<string, string> Models,
    decimal BudgetMaxCostUsd,
    int BudgetMaxLlmCalls,
    int Repeat,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    IReadOnlyList<ScenarioResult> Runs,
    EvalSummary Summary,
    Comparison? Comparison = null)
{
    public static JsonSerializerOptions Json { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };
}
