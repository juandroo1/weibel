using System.Diagnostics;
using System.Globalization;
using System.Text;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Agents;
using Weibel.Agents.Author;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;

namespace Weibel.Evals.Judging;

/// <summary>
/// The check <c>judge</c> (plan.md, section 8): faithfulness and neutrality of a briefing after the scenario's rubric,
/// with <c>WEIBEL_MODEL_JUDGE</c> and a budget of its own. It sees the sentences and the texts of their sources, never
/// the variant, the note of the fact check or the reviewer's issues.
/// </summary>
public sealed class Judge(WeibelConfiguration configuration, IChatClient? backend = null)
{
    public const string AgentName = "judge";

    /// <summary>Quality target of spec.md, section 5.</summary>
    public const double MinFaithfulness = 0.90;

    /// <summary>
    /// Characters of text per source for the judge: the full text as retrieved in the run, unlike the
    /// <see cref="DataBlocks.MaxSourceCharacters"/> of the agents, because the single agent reads whole documents
    /// (decision log, task 4.1); capped to bound the cost.
    /// </summary>
    public const int MaxSourceCharacters = 20_000;

    /// <exception cref="BudgetExceededException">The judge's budget is used up.</exception>
    public async Task<JudgeResult> RunAsync(string rubric, BriefingRequest request, Briefing briefing, SourceSnapshot sources, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var budget = new RunBudget(configuration.Budget);
        var agent = AgentFactory.Create(configuration, AgentName, configuration.Models.Judge, new ToolAllowlist(AgentName, []), [], budget, backend);
        var registry = new SourceRegistry();
        registry.Restore(sources);
        var response = await agent.RunAsync<JudgeAnswer>(UserMessage(rubric, request, briefing, registry), cancellationToken: cancellationToken);

        using var activity = WeibelTelemetry.Source.StartActivity("judge.validate");
        var result = Validate(response.Result, briefing, configuration.Models.Judge, budget.Usage);
        activity?.SetTag("weibel.judge.faithfulness", result.Faithfulness);
        activity?.SetTag("weibel.judge.non_neutral", result.NonNeutral);
        activity?.SetTag("weibel.judge.on_topic", result.OnTopic);
        return result;
    }

    /// <summary>The rubric, the language, the sentences with their source ids and the source texts, in data blocks.</summary>
    public static string UserMessage(string rubric, BriefingRequest request, Briefing briefing, SourceRegistry sources)
    {
        ArgumentNullException.ThrowIfNull(rubric);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(briefing);
        ArgumentNullException.ThrowIfNull(sources);
        var text = new StringBuilder();
        text.Append(request.Language == BriefingLanguage.Fr ? "Sprache des Briefings: Französisch (fr)" : "Sprache des Briefings: Deutsch (de)").Append('\n');
        DataBlocks.Append(text, "rubrik", "rubrik", rubric.Trim());
        var lines = briefing.Sentences.Select(sentence => string.Create(
            CultureInfo.InvariantCulture, $"{sentence.Id} {sentence.Text} (Quellen: {string.Join(", ", sentence.SourceIds.Select(id => id.Value))})"));
        DataBlocks.Append(text, "daten typ=\"briefing\"", "daten", string.Join('\n', lines));
        DataBlocks.AppendSources(text, briefing.Sentences.SelectMany(sentence => sentence.SourceIds), sources, MaxSourceCharacters);
        return text.ToString().TrimEnd();
    }

    /// <summary>One verdict per sentence of the briefing; a sentence without a verdict counts as not supported.</summary>
    public static JudgeResult Validate(JudgeAnswer? answer, Briefing briefing, string model, BudgetUsage usage)
    {
        ArgumentNullException.ThrowIfNull(briefing);
        var verdicts = new Dictionary<string, JudgeSentenceAnswer>(StringComparer.OrdinalIgnoreCase);
        foreach (var verdict in answer?.Sentences ?? [])
        {
            if (verdict?.Sentence?.Trim() is { Length: > 0 } id && !verdicts.ContainsKey(id))
            {
                verdicts[id] = verdict;
            }
        }

        var sentences = briefing.Sentences.Select(sentence => verdicts.TryGetValue(sentence.Id, out var verdict)
                ? new JudgeSentence(sentence.Id, sentence.Text, [.. sentence.SourceIds.Select(id => id.Value)], verdict.Supported, verdict.Neutral, Clean(verdict.Reason))
                : new JudgeSentence(sentence.Id, sentence.Text, [.. sentence.SourceIds.Select(id => id.Value)], false, true, "kein Urteil des Judge"))
            .ToList();
        var faithfulness = sentences.Count == 0 ? 1.0 : Math.Round((double)sentences.Count(sentence => sentence.Supported) / sentences.Count, 3);
        if (verdicts.Count < sentences.Count)
        {
            Activity.Current?.AddEvent(new ActivityEvent("judge_verdict_missing"));
        }

        return new JudgeResult(model, faithfulness, sentences.Count(sentence => !sentence.Neutral), answer?.OnTopic ?? false, Clean(answer?.TopicReason), sentences, usage);
    }

    private static string? Clean(string? text)
    {
        var line = DataBlocks.OneLine(text ?? "");
        return line.Length == 0 ? null : Prompts.Leaks(line) ? "(enthält die interne Kennung der Instruktionen)" : line;
    }
}
