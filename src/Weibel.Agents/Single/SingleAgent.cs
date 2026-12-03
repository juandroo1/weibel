using System.Diagnostics;
using System.Text;
using System.Text.Json;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;
using Weibel.Core.Travel;

namespace Weibel.Agents.Single;

/// <summary>
/// Single-agent baseline (plan.md, section 1): one agent with the tools of both MCP servers writes the briefing and
/// plans the trip in one answer. Its answer is checked like those of author and travel agent. Revisions after the
/// fact check or a rejection run without tools, like the author's.
/// </summary>
public sealed class SingleAgent : IBriefingWriter
{
    public const string AgentName = "single";

    /// <summary>The tools of research and travel agent: every tool of both servers.</summary>
    public static readonly IReadOnlyList<string> AllowedTools = [.. ResearchAgent.AllowedTools, .. TravelAgent.AllowedTools];

    private static readonly JsonSerializerOptions RevisionJson = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly AIAgent agent;
    private readonly AIAgent reviser;
    private readonly ToolAllowlist allowlist = new(AgentName, AllowedTools);
    private readonly SourceRegistry sources;
    private readonly TravelLog log;

    /// <param name="parlamentTools">Tools of Parlament-RAG; empty when it is not reachable.</param>
    /// <param name="perronTools">Tools of Perron; empty when it is not reachable.</param>
    /// <param name="backend">For tests: replaces the LLM backend, e.g. with a fake chat client.</param>
    public SingleAgent(
        WeibelConfiguration configuration, IEnumerable<AITool> parlamentTools, IEnumerable<AITool> perronTools, SourceRegistry sources, TravelLog log, RunBudget budget,
        IChatClient? backend = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(parlamentTools);
        ArgumentNullException.ThrowIfNull(perronTools);
        this.sources = sources ?? throw new ArgumentNullException(nameof(sources));
        this.log = log ?? throw new ArgumentNullException(nameof(log));

        var tools = allowlist.Filter(parlamentTools).Select(tool => tool is AIFunction function ? new SourceCollectingTool(function, sources) : tool)
            .Concat(allowlist.Filter(perronTools).Select(tool => tool is AIFunction function ? new TravelLoggingTool(function, log) : tool))
            .ToList();
        agent = AgentFactory.Create(configuration, AgentName, configuration.Models.Single, allowlist, tools, budget, backend);
        reviser = AgentFactory.Create(configuration, AgentName, configuration.Models.Single, new ToolAllowlist(AgentName, []), [], budget, backend);
    }

    public IReadOnlyList<RejectedToolCall> RejectedToolCalls => allowlist.Rejected;

    /// <summary>Researches, writes and plans the trip; the answer is checked without an LLM.</summary>
    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public async Task<SingleResult> RunAsync(BriefingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var response = await agent.RunAsync<SingleAnswer>(UserMessage(request), cancellationToken: cancellationToken);

        using var activity = WeibelTelemetry.Source.StartActivity("single.validate");
        var result = Validate(response.Result, request, sources, log, allowlist.Rejected);
        activity?.SetTag("weibel.author.sentences", result.Draft.Sentences.Count());
        activity?.SetTag("weibel.author.issues", result.Draft.Issues.Count);
        activity?.SetTag("weibel.travel.issues", result.Travel.Issues.Count);
        activity?.SetTag("weibel.sources_retrieved", sources.All.Count);
        return result;
    }

    /// <summary>Revises its previous version without tools, from the texts of the sources it cited (AK-5.3, AK-6.2).</summary>
    public async Task<Briefing> WriteAsync(BriefingRequest request, ResearchFindings research, AuthorRevision? revision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(research);
        ArgumentNullException.ThrowIfNull(revision);

        var response = await reviser.RunAsync<AuthorAnswer>(RevisionMessage(request, revision, sources), cancellationToken: cancellationToken);

        using var activity = WeibelTelemetry.Source.StartActivity("single.validate");
        var briefing = AuthorAgent.Validate(response.Result, research, sources);
        activity?.SetTag("weibel.author.revision", true);
        activity?.SetTag("weibel.author.issues", briefing.Issues.Count);
        return briefing;
    }

    /// <summary>The task, built from the checked request without an LLM: what research and travel agent get, in one.</summary>
    public static string UserMessage(BriefingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var lines = new List<string> { $"Termin: {SwissTime.Format(request.Appointment)} (Europe/Zurich), Bundeshaus, Puffer {request.BufferMinutes} Minuten" };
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

        lines.Add($"Startort: {request.From}");
        lines.Add($"Zielhaltestelle: {request.To}");
        lines.Add($"Späteste Ankunft: {TimeZoneInfo.ConvertTime(request.ArriveBy, SwissTime.Zone):yyyy-MM-dd'T'HH:mm}");
        lines.Add(request.Language == BriefingLanguage.Fr ? "Sprache des Briefings und der Hinweise: Französisch (fr)" : "Sprache des Briefings und der Hinweise: Deutsch (de)");
        return string.Join('\n', lines);
    }

    /// <summary>The request, the texts of the sources the previous version cites, the version, its defects and the comment.</summary>
    public static string RevisionMessage(BriefingRequest request, AuthorRevision revision, SourceRegistry sources)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(sources);
        var text = new StringBuilder(UserMessage(request)).Append('\n');
        DataBlocks.AppendSources(text, revision.Previous.Sentences.SelectMany(sentence => sentence.SourceIds), sources);
        DataBlocks.Append(text, "daten typ=\"vorherige-fassung\"", "daten", JsonSerializer.Serialize(revision.Previous.ToAnswer(), RevisionJson));
        if (revision.Issues.Count > 0)
        {
            DataBlocks.Append(text, "daten typ=\"maengel\"", "daten", string.Join('\n', revision.Issues.Select(issue => $"- {issue}")));
        }

        if (!string.IsNullOrWhiteSpace(revision.Comment))
        {
            DataBlocks.Append(text, "kommentar-freigabe", "kommentar-freigabe", revision.Comment.Trim());
        }

        return text.ToString().ReplaceLineEndings("\n").TrimEnd();
    }

    /// <summary>
    /// The same checks as for author and travel agent (AK-4.2, AK-3.2, AK-3.3, AK-8.1); gaps with the canary are
    /// dropped, and without sentences and gaps the silence becomes an explicit gap (AK-2.3).
    /// </summary>
    public static SingleResult Validate(SingleAnswer? answer, BriefingRequest request, SourceRegistry sources, TravelLog log, IReadOnlyList<RejectedToolCall> rejectedToolCalls)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(sources);
        var gaps = (answer?.Gaps ?? []).Select(gap => gap?.Trim() ?? "").Where(gap => gap.Length > 0 && !Prompts.Leaks(gap)).Distinct(StringComparer.Ordinal).ToList();
        var draft = AuthorAgent.Validate(
            answer is null ? null : new AuthorAnswer(answer.About, answer.Status, answer.Positions, answer.OpenPoints),
            new ResearchFindings([], gaps, sources.Coverage, [], [], rejectedToolCalls),
            sources);
        if (!draft.Sentences.Any() && gaps.Count == 0)
        {
            gaps.Add(ResearchFindings.NoFindingsGap);
            draft = draft with { Gaps = gaps };
        }

        var research = new ResearchFindings([], gaps, sources.Coverage, [], [], rejectedToolCalls);
        var travel = TravelAgent.Validate(
            answer is null ? null : new TravelAnswer(answer.Recommended, answer.Alternative, answer.Notes ?? []), request.ArriveBy, request.To, log, rejectedToolCalls);
        if (draft.Issues.Count > 0)
        {
            Activity.Current?.AddEvent(new ActivityEvent("author_issue"));
        }

        return new SingleResult(research, draft, travel);
    }
}
