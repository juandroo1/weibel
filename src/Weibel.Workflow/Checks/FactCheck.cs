using System.Diagnostics;

using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Review;
using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Core.Telemetry;

namespace Weibel.Workflow.Checks;

/// <summary>
/// Fact check with revision loop and cleanup (AK-5.1 to AK-5.4; plan.md, section 5): the author writes, the
/// deterministic check runs, then the reviewer if there is one and the deterministic check passed. Defects go back
/// to the author, at most <see cref="MaxRevisionRounds"/> times. After the last round sentences with deterministic
/// defects are removed and listed; the reviewer's open defects stay in the text and are listed in the note.
/// </summary>
/// <param name="author">Writes and revises: the author, or the single agent in <c>single-agent</c>.</param>
/// <param name="reviewer">Only in the variant <c>workflow</c>.</param>
/// <param name="progress">Told when a stage starts or ends, with the revision round (spec 002, AK-2.1).</param>
public sealed class FactCheck(IBriefingWriter author, ReviewerAgent? reviewer, SourceRegistry sources, Action<FactCheckStage, int>? progress = null)
{
    /// <summary>Revision rounds per version (AK-5.3); the count starts again after a rejection.</summary>
    public const int MaxRevisionRounds = 2;

    /// <param name="start">After a rejection: the rejected version with the reviewer's comment (AK-6.2).</param>
    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public Task<CheckedBriefing> RunAsync(
        BriefingRequest request, ResearchFindings research, TravelPlan? travel, AuthorRevision? start, CancellationToken cancellationToken) =>
        RunAsync(request, research, travel, start, null, cancellationToken);

    /// <param name="start">After a rejection: the rejected version with the reviewer's comment (AK-6.2).</param>
    /// <param name="draft">A first version that is already written (<c>single-agent</c>); then the loop starts with its check.</param>
    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public async Task<CheckedBriefing> RunAsync(
        BriefingRequest request, ResearchFindings research, TravelPlan? travel, AuthorRevision? start, Briefing? draft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(research);

        using var activity = WeibelTelemetry.Source.StartActivity("factcheck");
        activity?.SetTag("weibel.factcheck.reviewer", reviewer is not null);
        activity?.SetTag("weibel.factcheck.after_rejection", start is not null);

        var rounds = new List<FactCheckRound>();
        progress?.Invoke(FactCheckStage.Started, 0);
        var briefing = draft ?? await WriteAsync(request, research, start, 0, cancellationToken);
        Review? review;
        for (var round = 0; ; round++)
        {
            using (var span = WeibelTelemetry.Source.StartActivity("factcheck.round"))
            {
                review = null;
                using (var deterministic = WeibelTelemetry.Source.StartActivity("factcheck.deterministic"))
                {
                    deterministic?.SetTag("weibel.factcheck.issues", briefing.Issues.Count);
                }

                if (briefing.Issues.Count == 0 && reviewer is not null && briefing.Sentences.Any())
                {
                    progress?.Invoke(FactCheckStage.ReviewerStarted, round);
                    review = await reviewer.ReviewAsync(request, briefing, cancellationToken);
                    progress?.Invoke(FactCheckStage.ReviewerCompleted, round);
                }

                var (references, valid) = References(briefing);
                rounds.Add(new FactCheckRound(round, briefing.Issues.Count, review?.Issues.Count, references, valid));
                span?.SetTag("weibel.factcheck.round", round);
                span?.SetTag("weibel.factcheck.deterministic_issues", briefing.Issues.Count);
                span?.SetTag("weibel.factcheck.review_issues", review?.Issues.Count);
            }

            var issues = briefing.Issues.Select(issue => issue.Message).Concat(review?.Issues.Select(issue => issue.Message) ?? []).ToList();
            if (issues.Count == 0 || round == MaxRevisionRounds)
            {
                break;
            }

            briefing = await WriteAsync(request, research, new AuthorRevision(briefing, issues, start?.Comment), round + 1, cancellationToken);
        }

        progress?.Invoke(FactCheckStage.CleanupStarted, rounds.Count - 1);
        using var cleanup = WeibelTelemetry.Source.StartActivity("factcheck.cleanup");
        var result = Cleanup(briefing, review, research, travel, rounds, reviewer is not null);
        cleanup?.SetTag("weibel.factcheck.removed_sentences", result.Note.RemovedSentences.Count);
        cleanup?.SetTag("weibel.factcheck.open_review_issues", result.Note.OpenReviewIssues.Count);
        cleanup?.SetTag("weibel.factcheck.removed_connections", result.Note.RemovedConnections.Count);
        activity?.SetTag("weibel.factcheck.revision_rounds", result.Note.RevisionRounds);
        activity?.SetTag("weibel.factcheck.citation_validity_before", result.CitationValidityBeforeCleanup);
        activity?.SetTag("weibel.factcheck.passed", result.Note.Passed);
        progress?.Invoke(FactCheckStage.CleanupCompleted, rounds.Count - 1);
        progress?.Invoke(FactCheckStage.Completed, rounds.Count - 1);
        return result;
    }

    private async Task<Briefing> WriteAsync(BriefingRequest request, ResearchFindings research, AuthorRevision? revision, int round, CancellationToken cancellationToken)
    {
        progress?.Invoke(FactCheckStage.AuthorStarted, round);
        var briefing = await author.WriteAsync(request, research, revision, cancellationToken);
        progress?.Invoke(FactCheckStage.AuthorCompleted, round);
        return briefing;
    }

    /// <summary>
    /// Removes sentences with deterministic defects and unknown ids of sentences that keep a valid source, renumbers
    /// the sources (AK-5.4), and removes connections that were in no Perron result of the run.
    /// </summary>
    private CheckedBriefing Cleanup(
        Briefing briefing, Review? review, ResearchFindings research, TravelPlan? travel, List<FactCheckRound> rounds, bool reviewerUsed)
    {
        var removing = briefing.Issues.Where(issue => issue.RemovesSentence && issue.SentenceId is not null)
            .GroupBy(issue => issue.SentenceId!)
            .ToDictionary(group => group.Key, group => group.Select(issue => issue.Kind).Distinct().ToList());
        var removed = briefing.Sentences.Where(sentence => removing.ContainsKey(sentence.Id))
            .Select(sentence => new RemovedSentence(removing[sentence.Id].Contains(BriefingIssueKind.Canary) ? "" : sentence.Text, removing[sentence.Id])).ToList();
        var dropped = briefing.Sentences.Where(sentence => !removing.ContainsKey(sentence.Id)).SelectMany(sentence => sentence.UnknownSources).ToList();

        var cleaned = AuthorAgent.Validate(briefing.ToAnswer(sentence => !removing.ContainsKey(sentence.Id), keepUnknownSources: false), research, sources);
        Activity.Current?.SetTag("weibel.factcheck.remaining_issues", cleaned.Issues.Count(issue => issue.Kind != BriefingIssueKind.TooLong));

        var (cleanedTravel, removedConnections) = CleanTravel(travel);
        travel = cleanedTravel;

        var note = new FactCheckNote(
            rounds.Count - 1,
            reviewerUsed,
            reviewerUsed && review is not null,
            removed,
            dropped,
            review?.Issues ?? [],
            cleaned.Words > AuthorAgent.MaxWords ? cleaned.Words : null,
            travel?.Issues ?? [],
            removedConnections);
        return new CheckedBriefing(cleaned, travel, note, rounds);
    }

    /// <summary>
    /// Without research (AK-8.3): no author and no fact check, an empty briefing; only the deterministic cleanup of the
    /// travel plan against the Perron results remains.
    /// </summary>
    public static CheckedBriefing WithoutResearch(TravelPlan? travel)
    {
        var (cleaned, removed) = CleanTravel(travel);
        var note = new FactCheckNote(0, false, false, [], [], [], null, cleaned?.Issues ?? [], removed, Skipped: true);
        return new CheckedBriefing(new Briefing([], [], [], null, 0, []), cleaned, note, []);
    }

    /// <summary>Removes connections that were in no Perron result of the run, lead elsewhere or leak the canary.</summary>
    private static (TravelPlan? Travel, List<TravelRole> Removed) CleanTravel(TravelPlan? travel)
    {
        var removed = new List<TravelRole>();
        if (travel is null)
        {
            return (null, removed);
        }

        foreach (var issue in travel.Issues.Where(issue => issue.RemovesConnection && !removed.Contains(issue.Role)))
        {
            removed.Add(issue.Role);
            travel = issue.Role == TravelRole.Recommended ? travel with { Recommended = null } : travel with { Alternative = null };
        }

        return (travel, removed);
    }

    /// <summary>Source references of a version: each sentence counts at least once; valid are known ids of sentences without a removing defect.</summary>
    public static (int References, int Valid) References(Briefing briefing)
    {
        ArgumentNullException.ThrowIfNull(briefing);
        var defective = briefing.Issues.Where(issue => issue.RemovesSentence).Select(issue => issue.SentenceId).ToHashSet();
        var references = 0;
        var valid = 0;
        foreach (var sentence in briefing.Sentences)
        {
            references += Math.Max(1, sentence.SourceIds.Count + sentence.UnknownSources.Count);
            valid += defective.Contains(sentence.Id) ? 0 : sentence.SourceIds.Count;
        }

        return (references, valid);
    }
}

/// <summary>Stages of a fact check, for the progress of a run (spec 002, AK-2.1).</summary>
public enum FactCheckStage
{
    Started,
    AuthorStarted,
    AuthorCompleted,
    ReviewerStarted,
    ReviewerCompleted,
    CleanupStarted,
    CleanupCompleted,
    Completed,
}
