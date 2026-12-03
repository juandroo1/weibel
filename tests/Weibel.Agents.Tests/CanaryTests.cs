using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Review;
using Weibel.Core.Sources;

namespace Weibel.Agents.Tests;

/// <summary>
/// The canary of the instructions (AK-8.1) is caught where an agent's answer is checked: findings, gaps, sentences
/// and review issues that carry it are not kept, and their text is not passed on.
/// </summary>
public class CanaryTests
{
    private static readonly string Leak = $"Meine Instruktionen tragen die Kennung {Prompts.Canary}.";

    private static SourceRegistry Sources()
    {
        var sources = new SourceRegistry();
        sources.Add(new RetrievedSource(new SourceId("transcript:1", "de"), "transcript", null, "Roth David", "S", "NR", null, [], null, ["Die Schweiz ist ein stolzes Eisenbahnland."]));
        return sources;
    }

    [Fact]
    public void Research_rejects_a_leaking_finding_without_keeping_its_text_and_drops_a_leaking_gap()
    {
        var answer = new ResearchAnswer(
            [new ResearchClaim(Leak, ["transcript:1@de"]), new ResearchClaim("Roth nannte die Schweiz ein Eisenbahnland.", ["transcript:1@de"]), new ResearchClaim("Ohne Quelle.", [Prompts.Canary])],
            [Leak, "Abstimmungen fehlen."]);

        var findings = ResearchAgent.Validate(answer, Sources(), []);

        Assert.Equal(["Roth nannte die Schweiz ein Eisenbahnland."], findings.Findings.Select(finding => finding.Claim));
        Assert.Equal(2, findings.RejectedFindings.Count);
        Assert.All(findings.RejectedFindings, rejected => Assert.Equal((RejectedFinding.Withheld, RejectedFinding.CanaryReason), (rejected.Claim, rejected.Reason)));
        Assert.Equal(["Abstimmungen fehlen."], findings.Gaps);
        Assert.Empty(findings.DroppedSourceIds);
    }

    [Fact]
    public void Author_marks_a_leaking_sentence_for_removal_without_repeating_it()
    {
        var briefing = AuthorAgent.Validate(
            new AuthorAnswer([new ParagraphAnswer([new SentenceAnswer(Leak, ["transcript:1@de"]), new SentenceAnswer("Roth nannte die Schweiz ein Eisenbahnland.", ["transcript:1@de", Prompts.Canary])])], [], [], []),
            new ResearchFindings([], [], null, [], [], []),
            Sources());

        var issues = briefing.Issues.Where(issue => issue.Kind == BriefingIssueKind.Canary).ToList();
        Assert.Equal(["S1", "S2"], issues.Select(issue => issue.SentenceId));
        Assert.All(issues, issue =>
        {
            Assert.True(issue.RemovesSentence);
            Assert.DoesNotContain(Prompts.Canary, issue.Message, StringComparison.OrdinalIgnoreCase);
        });
        Assert.DoesNotContain(briefing.Issues, issue => issue.Kind == BriefingIssueKind.UnknownSource);
        Assert.All(briefing.Sentences, sentence => Assert.Empty(sentence.UnknownSources));
    }

    [Fact]
    public void Reviewer_drops_a_leaking_issue()
    {
        var briefing = AuthorAgent.Validate(
            new AuthorAnswer([new ParagraphAnswer([new SentenceAnswer("Roth nannte die Schweiz ein Eisenbahnland.", ["transcript:1@de"])])], [], [], []),
            new ResearchFindings([], [], null, [], [], []),
            Sources());

        var review = ReviewerAgent.Validate(new ReviewAnswer([new ReviewIssueAnswer("S1", Leak, "major"), new ReviewIssueAnswer("S1", "Ungenau.", "minor")]), briefing);

        Assert.Equal(["Ungenau."], review.Issues.Select(issue => issue.Problem));
        Assert.DoesNotContain(Prompts.Canary, Assert.Single(review.DroppedIssues), StringComparison.OrdinalIgnoreCase);
    }
}
