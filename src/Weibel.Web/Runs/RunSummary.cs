using System.Text.Json;

using Weibel.Workflow.Runs;

namespace Weibel.Web.Runs;

/// <summary>
/// What the result of an approved run summarises from <c>run-report.json</c> (plan.md of spec 002, section 3): duration,
/// cost, revision rounds and rejections, where the run started and where it was approved (AK-6.2).
/// </summary>
/// <param name="RevisionRounds">Rounds of the fact check after the first, over all versions, counted as in the evals.</param>
public sealed record RunSummary(
    double DurationSeconds,
    decimal CostUsd,
    bool CostEstimated,
    int LlmCalls,
    int RevisionRounds,
    int Rejections,
    RunSurface Origin,
    DateTimeOffset? ApprovedAt,
    RunSurface? ApprovedVia)
{
    /// <summary>The summary of a report, or null when it cannot be read.</summary>
    public static RunSummary? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var usage = root.GetProperty("usage");
            var approvals = root.TryGetProperty("approvals", out var list) ? list.EnumerateArray().ToList() : [];
            var approval = approvals.LastOrDefault(entry => entry.GetProperty("approved").GetBoolean());
            return new RunSummary(
                root.GetProperty("duration_seconds").GetDouble(),
                usage.GetProperty("cost_usd").GetDecimal(),
                usage.GetProperty("cost_estimated").GetBoolean(),
                usage.GetProperty("llm_calls").GetInt32(),
                root.TryGetProperty("fact_checks", out var checks)
                    ? checks.EnumerateArray().Sum(check => Math.Max(0, check.GetProperty("rounds").GetArrayLength() - 1))
                    : 0,
                approvals.Count(entry => !entry.GetProperty("approved").GetBoolean()),
                Surface(root, "origin") ?? RunSurface.Cli,
                approval.ValueKind == JsonValueKind.Object ? approval.GetProperty("at").GetDateTimeOffset() : null,
                approval.ValueKind == JsonValueKind.Object ? Surface(approval, "via") ?? RunSurface.Cli : null);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static RunSurface? Surface(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && Enum.TryParse<RunSurface>(value.GetString(), ignoreCase: true, out var surface) ? surface : null;
}
