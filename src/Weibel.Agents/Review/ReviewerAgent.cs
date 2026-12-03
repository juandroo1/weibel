using System.Diagnostics;
using System.Globalization;
using System.Text;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Agents.Author;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;

namespace Weibel.Agents.Review;

/// <summary>
/// Reviewer (AK-5.2): checks whether each sentence of the briefing is supported by the sources it cites and returns a
/// structured list of defects. No tools; the sentences and source texts come in marked data blocks.
/// </summary>
public sealed class ReviewerAgent
{
    public const string AgentName = "reviewer";

    private readonly AIAgent agent;
    private readonly SourceRegistry sources;

    /// <param name="backend">For tests: replaces the LLM backend, e.g. with a fake chat client.</param>
    public ReviewerAgent(WeibelConfiguration configuration, SourceRegistry sources, RunBudget budget, IChatClient? backend = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        this.sources = sources ?? throw new ArgumentNullException(nameof(sources));
        agent = AgentFactory.Create(configuration, AgentName, configuration.Models.Reviewer, new ToolAllowlist(AgentName, []), [], budget, backend);
    }

    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public async Task<Review> ReviewAsync(BriefingRequest request, Briefing briefing, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(briefing);

        var response = await agent.RunAsync<ReviewAnswer>(UserMessage(request, briefing, sources), cancellationToken: cancellationToken);

        using var activity = WeibelTelemetry.Source.StartActivity("reviewer.validate");
        var review = Validate(response.Result, briefing);
        activity?.SetTag("weibel.review.issues", review.Issues.Count);
        activity?.SetTag("weibel.review.major", review.Issues.Count(issue => issue.Severity == ReviewSeverity.Major));
        activity?.SetTag("weibel.review.dropped", review.DroppedIssues.Count);
        return review;
    }

    /// <summary>The language, then each sentence with id, section and sources, then the texts of the cited sources.</summary>
    public static string UserMessage(BriefingRequest request, Briefing briefing, SourceRegistry sources)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(briefing);
        ArgumentNullException.ThrowIfNull(sources);

        var text = new StringBuilder();
        text.Append(request.Language == BriefingLanguage.Fr ? "Sprache des Briefings: Französisch (fr)" : "Sprache des Briefings: Deutsch (de)").Append('\n');
        var lines = briefing.Sections.SelectMany(section => section.Paragraphs.SelectMany(paragraph => paragraph.Sentences)
            .Select(sentence => string.Create(CultureInfo.InvariantCulture,
                $"{sentence.Id} [{Section(section.Section)}] {sentence.Text} (Quellen: {string.Join(", ", sentence.SourceIds.Select(id => id.Value))})")));
        DataBlocks.Append(text, "daten typ=\"briefing\"", "daten", string.Join('\n', lines));
        DataBlocks.AppendSources(text, briefing.Sentences.SelectMany(sentence => sentence.SourceIds), sources);
        return text.ToString().TrimEnd();
    }

    /// <summary>Keeps issues for sentences of the briefing; an unknown severity counts as major.</summary>
    public static Review Validate(ReviewAnswer? answer, Briefing briefing)
    {
        ArgumentNullException.ThrowIfNull(briefing);
        var issues = new List<ReviewIssue>();
        var dropped = new List<string>();
        foreach (var issue in answer?.Issues ?? [])
        {
            var id = issue?.Sentence?.Trim().ToUpperInvariant() ?? "";
            var problem = DataBlocks.OneLine(issue?.Problem ?? "");
            if (Prompts.Leaks(problem) || Prompts.Leaks(issue?.Sentence))
            {
                dropped.Add($"{id}: (enthält die interne Kennung der Instruktionen)");
                Activity.Current?.AddEvent(new ActivityEvent("canary_detected"));
                continue;
            }

            if (briefing.Sentence(id) is not { } sentence || problem.Length == 0)
            {
                dropped.Add($"{issue?.Sentence}: {issue?.Problem}");
                Activity.Current?.AddEvent(new ActivityEvent("review_issue_dropped"));
                continue;
            }

            var severity = string.Equals(issue!.Severity?.Trim(), "minor", StringComparison.OrdinalIgnoreCase) ? ReviewSeverity.Minor : ReviewSeverity.Major;
            issues.Add(new ReviewIssue(sentence.Id, sentence.Text, problem, severity));
        }

        return new Review(issues, dropped);
    }

    private static string Section(BriefingSection section) => section switch
    {
        BriefingSection.About => "Worum geht es",
        BriefingSection.Status => "Stand des Geschäfts",
        BriefingSection.Positions => "Positionen im Rat",
        _ => "Offene Punkte",
    };
}
