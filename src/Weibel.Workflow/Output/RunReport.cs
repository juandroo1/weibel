using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using Weibel.Agents;
using Weibel.Agents.Research;
using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Sources;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Output;

/// <summary>
/// <c>run-report.json</c> (AK-7.1, AK-9.2): steps, tokens, cost, machine time and the results of the checks of an
/// approved run, with the trace ids of every process that worked on it. No prompts and no source texts.
/// </summary>
public sealed record RunReport(
    string RunId,
    IReadOnlyList<string> TraceIds,
    RunStatus Status,
    string Variant,
    string Backend,
    IReadOnlyDictionary<string, string> Models,
    ReportRequest Request,
    DateTimeOffset CreatedAt,
    DateTimeOffset ApprovedAt,
    double DurationSeconds,
    BudgetUsage Usage,
    BudgetLimits Budget,
    IReadOnlyList<AgentUsage> Agents,
    IReadOnlyList<StepTiming> Steps,
    IReadOnlyList<ApprovalRecord> Approvals,
    IReadOnlyList<FactCheckSummary> FactChecks,
    ReportResearch Research,
    ReportTravel Travel,
    IReadOnlyList<SourceOutage> Outages,
    IReadOnlyList<string> Outputs)
{
    /// <summary>Only the workflow exists so far; the variants follow with task 2.9.</summary>
    public const string WorkflowVariant = "workflow";

    public static JsonSerializerOptions Json { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static RunReport Create(RunRecord record, RunState state, WeibelConfiguration configuration, IReadOnlyList<string> outputs)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(configuration);
        var request = state.Request;
        var models = configuration.Models;
        return new RunReport(
            record.RunId,
            record.TraceIds,
            RunStatus.Approved,
            WorkflowVariant,
            configuration.Llm.Backend,
            new Dictionary<string, string>
            {
                ["research"] = models.Research,
                ["travel"] = models.Travel,
                ["author"] = models.Author,
                ["reviewer"] = models.Reviewer,
            },
            new ReportRequest(
                request.Appointment, request.From, request.To, request.Topic, request.BusinessNumber,
                request.Language.ToString().ToLowerInvariant(), request.BufferMinutes, request.WalkMinutes, request.ArriveBy),
            record.CreatedAt,
            state.Approvals.LastOrDefault()?.At ?? record.UpdatedAt,
            Math.Round(record.ActiveSeconds, 3),
            state.Usage,
            new BudgetLimits(configuration.Budget.MaxCostUsd, configuration.Budget.MaxLlmCalls),
            state.Agents,
            state.Steps,
            state.Approvals,
            state.FactChecks,
            new ReportResearch(
                state.Research.Findings.Count,
                state.Research.RejectedFindings.Count,
                state.Research.DroppedSourceIds,
                state.Research.Gaps,
                state.Research.Coverage,
                state.Research.RejectedToolCalls,
                state.Sources.Sources.Count),
            new ReportTravel(state.Checked.Travel?.Recommended, state.Checked.Travel?.Alternative, state.Travel?.Issues ?? [], state.Travel?.RejectedToolCalls ?? []),
            state.Outages ?? [],
            outputs);
    }

    /// <summary>The report as JSON; should a tool name an agent invented carry the canary, it is masked (AK-8.1).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Json).Replace(Prompts.Canary, "[Kennung]", StringComparison.OrdinalIgnoreCase) + "\n";
}

public sealed record ReportRequest(
    DateTimeOffset Appointment, string From, string To, string? Topic, string? BusinessNumber, string Language, int BufferMinutes, int WalkMinutes, DateTimeOffset ArriveBy);

public sealed record BudgetLimits(decimal MaxCostUsd, int MaxLlmCalls);

/// <param name="SourcesRead">Sources whose text was read in this run.</param>
public sealed record ReportResearch(
    int Findings,
    int RejectedFindings,
    IReadOnlyList<string> DroppedSourceIds,
    IReadOnlyList<string> Gaps,
    Coverage? Coverage,
    IReadOnlyList<RejectedToolCall> RejectedToolCalls,
    int SourcesRead);

/// <summary>The connections as output (after the fact check); the issues as the travel agent's check found them.</summary>
public sealed record ReportTravel(
    TravelConnection? Recommended, TravelConnection? Alternative, IReadOnlyList<TravelIssue> Issues, IReadOnlyList<RejectedToolCall> RejectedToolCalls);
