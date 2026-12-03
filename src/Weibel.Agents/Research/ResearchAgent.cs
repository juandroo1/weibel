using System.Diagnostics;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;

namespace Weibel.Agents.Research;

/// <summary>
/// Research agent (AK-2.1 to AK-2.3): searches Parlament-RAG with its tools only, records every source read in the
/// run's <see cref="SourceRegistry"/> and returns findings whose sources were all retrieved in this run.
/// </summary>
public sealed class ResearchAgent
{
    public const string AgentName = "research";

    /// <summary>The Parlament tools, and nothing else (AK-2.1).</summary>
    public static readonly IReadOnlyList<string> AllowedTools = ["search_debates", "get_document", "get_business"];

    private readonly AIAgent agent;
    private readonly ToolAllowlist allowlist = new(AgentName, AllowedTools);
    private readonly SourceRegistry sources;

    /// <param name="parlamentTools">Tools of the Parlament MCP server; others are filtered out.</param>
    /// <param name="backend">For tests: replaces the LLM backend, e.g. with a fake chat client.</param>
    public ResearchAgent(WeibelConfiguration configuration, IEnumerable<AITool> parlamentTools, SourceRegistry sources, RunBudget budget, IChatClient? backend = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(parlamentTools);
        this.sources = sources ?? throw new ArgumentNullException(nameof(sources));

        var tools = allowlist.Filter(parlamentTools)
            .Select(tool => tool is AIFunction function ? new SourceCollectingTool(function, sources) : tool)
            .ToList();
        var chatClient = allowlist.Observe(ChatClientFactory.Create(configuration, configuration.Models.Research, budget, backend));
        var builder = new ChatClientAgent(chatClient, Prompts.Load(AgentName), AgentName, tools: tools)
            .AsBuilder()
            .UseOpenTelemetry(WeibelTelemetry.AgentSourceName, telemetry => telemetry.EnableSensitiveData = configuration.Telemetry.TraceSensitive);
        agent = allowlist.Guard(builder).Build();
    }

    public IReadOnlyList<RejectedToolCall> RejectedToolCalls => allowlist.Rejected;

    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public async Task<ResearchFindings> RunAsync(BriefingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var response = await agent.RunAsync<ResearchAnswer>(UserMessage(request), cancellationToken: cancellationToken);

        using var activity = WeibelTelemetry.Source.StartActivity("research.validate");
        var findings = Validate(response.Result, sources, allowlist.Rejected);
        activity?.SetTag("weibel.findings", findings.Findings.Count);
        activity?.SetTag("weibel.findings_rejected", findings.RejectedFindings.Count);
        activity?.SetTag("weibel.source_ids_dropped", findings.DroppedSourceIds.Count);
        activity?.SetTag("weibel.sources_retrieved", sources.All.Count);
        activity?.SetTag("weibel.gaps", findings.Gaps.Count);
        return findings;
    }

    /// <summary>The task for the agent, built from the checked request without an LLM.</summary>
    public static string UserMessage(BriefingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var lines = new List<string> { $"Termin: {SwissTime.Format(request.Appointment)} (Europe/Zurich)" };
        if (request.BusinessNumber is not null)
        {
            lines.Add($"Geschäftsnummer: {request.BusinessNumber}");
            if (request.Topic is not null)
            {
                lines.Add($"Thema zur Verfeinerung: {request.Topic}");
            }
        }
        else
        {
            lines.Add($"Thema: {request.Topic}");
        }

        lines.Add(request.Language == BriefingLanguage.Fr ? "Sprache der Erkenntnisse: Französisch (fr)" : "Sprache der Erkenntnisse: Deutsch (de)");
        return string.Join('\n', lines);
    }

    /// <summary>
    /// Keeps only sources retrieved in this run (AK-2.2): unknown ids are dropped, an id without language is resolved
    /// when the key was read in one language only, a finding left without sources is rejected. Without findings and
    /// gaps the agent's silence becomes an explicit gap (AK-2.3).
    /// </summary>
    public static ResearchFindings Validate(ResearchAnswer? answer, SourceRegistry sources, IReadOnlyList<RejectedToolCall> rejectedToolCalls)
    {
        ArgumentNullException.ThrowIfNull(sources);

        var findings = new List<Finding>();
        var rejected = new List<RejectedFinding>();
        var dropped = new List<string>();

        foreach (var claim in answer?.Findings ?? [])
        {
            var text = claim.Claim?.Trim() ?? "";
            var ids = claim.SourceIds ?? [];
            if (text.Length == 0)
            {
                rejected.Add(new RejectedFinding(text, ids, "leere Aussage"));
                continue;
            }

            var valid = new List<SourceId>();
            foreach (var raw in ids)
            {
                if (Resolve(raw, sources) is { } id)
                {
                    if (!valid.Contains(id))
                    {
                        valid.Add(id);
                    }
                }
                else
                {
                    dropped.Add(raw);
                }
            }

            if (valid.Count == 0)
            {
                rejected.Add(new RejectedFinding(text, ids, "keine in diesem Lauf abgerufene Quelle"));
                Activity.Current?.AddEvent(new ActivityEvent("finding_rejected"));
                continue;
            }

            findings.Add(new Finding(text, valid));
        }

        var gaps = (answer?.Gaps ?? []).Select(gap => gap?.Trim() ?? "").Where(gap => gap.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (findings.Count == 0 && gaps.Count == 0)
        {
            gaps.Add(ResearchFindings.NoFindingsGap);
        }

        return new ResearchFindings(findings, gaps, sources.Coverage, dropped, rejected, rejectedToolCalls);
    }

    private static SourceId? Resolve(string? raw, SourceRegistry sources)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (SourceId.TryParse(text, out var id))
        {
            return sources.TryGet(id, out _) ? id : null;
        }

        return sources.WithKey(text) is [var only] ? only : null;
    }

}
