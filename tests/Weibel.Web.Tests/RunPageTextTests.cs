using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Words of the page of a briefing (spec 003, task 1.2, AK-4.1, AK-5.1): glossary and plain language.</summary>
public sealed class RunPageTextTests
{
    [Theory]
    [InlineData(RunStep.Research, 0, 0, "Parlament durchsuchen")]
    [InlineData(RunStep.Travel, 0, 0, "Anreise planen")]
    [InlineData(RunStep.Single, 0, 0, "Recherche und Anreise")]
    [InlineData(RunStep.Author, 0, 0, "Briefing schreiben")]
    [InlineData(RunStep.Author, 1, 0, "Briefing überarbeiten")]
    [InlineData(RunStep.Author, 0, 1, "Briefing überarbeiten")]
    [InlineData(RunStep.FactCheck, 0, 0, "Belege prüfen")]
    [InlineData(RunStep.Reviewer, 0, 0, "Inhalt prüfen")]
    [InlineData(RunStep.Cleanup, 0, 0, "Unbelegtes entfernen")]
    [InlineData(RunStep.Approval, 0, 0, "Deine Freigabe")]
    [InlineData(RunStep.Output, 0, 0, "Dateien erstellen")]
    public void Steps_are_named_after_the_glossary(RunStep step, int round, int version, string name)
    {
        Assert.Equal(name, RunPageText.StepName(step, round, version));
    }

    [Theory]
    [InlineData(RunStep.Author, 0, 0, "Entwurf")]
    [InlineData(RunStep.Author, 2, 0, "Überarbeitung 2")]
    [InlineData(RunStep.FactCheck, 1, 0, "Runde 2")]
    [InlineData(RunStep.Reviewer, 0, 1, "Runde 1, nach deinem Kommentar 1")]
    [InlineData(RunStep.Cleanup, 0, 2, "nach deinem Kommentar 2")]
    [InlineData(RunStep.Research, 0, 0, null)]
    [InlineData(RunStep.Output, 0, 1, null)]
    public void Details_count_as_people_do(RunStep step, int round, int version, string? detail)
    {
        Assert.Equal(detail, RunPageText.Detail(step, round, version));
    }

    [Theory]
    [InlineData(1, "Kein Briefing: Du hast es einmal abgelehnt.")]
    [InlineData(3, "Kein Briefing: Du hast es dreimal abgelehnt.")]
    [InlineData(5, "Kein Briefing: Du hast es 5-mal abgelehnt.")]
    public void The_end_after_rejections_counts_in_words(int rejections, string title)
    {
        Assert.Equal(title, RunPageText.RejectedTitle(rejections));
    }

    [Fact]
    public void Every_text_keeps_to_the_glossary()
    {
        var texts = typeof(RunPageText).GetFields()
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .Concat(Enum.GetValues<RunStep>().Select(step => RunPageText.StepName(step)))
            .Concat([RunPageText.RejectedTitle(3), RunPageText.EndTitle(RunStatus.Cancelled, RunCoordinator.ShutdownMessage)]);

        Assert.All(texts, text => Assert.Empty(Blocklist.Words($"<p>{text}</p>")));
    }
}
