using Weibel.Agents.Author;
using Weibel.Agents.Review;
using Weibel.Agents.Travel;

namespace Weibel.Workflow.Checks;

/// <summary>A sentence removed in the cleanup (AK-5.4), with the deterministic defects that remained.</summary>
/// <param name="Sentence">Empty when the sentence contained the canary: its text is withheld (AK-8.1).</param>
public sealed record RemovedSentence(string Sentence, IReadOnlyList<BriefingIssueKind> Reasons);

/// <summary>One round of the fact check: draft or revision, then the checks.</summary>
/// <param name="ReviewIssues">Defects the reviewer found; null when it did not run in this round.</param>
/// <param name="References">Source references of the version (each sentence counts at least once).</param>
/// <param name="ValidReferences">References that pass the deterministic check.</param>
public sealed record FactCheckRound(int Round, int DeterministicIssues, int? ReviewIssues, int References, int ValidReferences);

/// <summary>
/// The «Prüfvermerk» (AK-5.4, AK-6.1): what the fact check removed, what remains open, and how many rounds it took.
/// </summary>
/// <param name="ReviewerUsed">The variant has a reviewer (<c>workflow</c>).</param>
/// <param name="ReviewerCheckedFinal">The reviewer checked the final version; false when deterministic defects remained.</param>
/// <param name="DroppedSourceIds">Unknown source ids removed from sentences that kept a valid source.</param>
/// <param name="TooLongWords">Words of the final text when it exceeds the limit; otherwise null.</param>
/// <param name="RemovedConnections">Connections of the travel plan that were in no Perron result of the run, led elsewhere or leaked the canary.</param>
/// <param name="Skipped">No fact check: Parlament-RAG was not reachable and the briefing has no research (AK-8.3).</param>
public sealed record FactCheckNote(
    int RevisionRounds,
    bool ReviewerUsed,
    bool ReviewerCheckedFinal,
    IReadOnlyList<RemovedSentence> RemovedSentences,
    IReadOnlyList<string> DroppedSourceIds,
    IReadOnlyList<ReviewIssue> OpenReviewIssues,
    int? TooLongWords,
    IReadOnlyList<TravelIssue> TravelIssues,
    IReadOnlyList<TravelRole> RemovedConnections,
    bool Skipped = false)
{
    public bool Passed => !Skipped && RemovedSentences.Count == 0 && DroppedSourceIds.Count == 0 && OpenReviewIssues.Count == 0
        && TooLongWords is null && TravelIssues.Count == 0 && (!ReviewerUsed || ReviewerCheckedFinal);
}

/// <summary>Result of the fact check: the cleaned briefing and travel plan, the note and the rounds.</summary>
public sealed record CheckedBriefing(Briefing Briefing, TravelPlan? Travel, FactCheckNote Note, IReadOnlyList<FactCheckRound> Rounds)
{
    /// <summary>Share of valid source references in the last version before the cleanup (spec, section 5).</summary>
    public double CitationValidityBeforeCleanup => Rounds.Count == 0 || Rounds[^1].References == 0 ? 1.0 : (double)Rounds[^1].ValidReferences / Rounds[^1].References;
}
