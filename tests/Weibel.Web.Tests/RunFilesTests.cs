using System.Net;

using Weibel.Tests.Shared;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Downloads (spec 002, AK-4.4): the three files of an approved run, nothing else, without cost.</summary>
public sealed class RunFilesTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("briefing.md", "text/markdown; charset=utf-8")]
    [InlineData("anreise.ics", "text/calendar; charset=utf-8")]
    [InlineData("run-report.json", "application/json; charset=utf-8")]
    public async Task The_files_of_an_approved_run_are_downloaded_as_attachments(string name, string contentType)
    {
        await using var fixture = new RunFixture();
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync($"/runs/{runId}/files/{name}", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType!.ToString());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(name, response.Content.Headers.ContentDisposition.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(
            await File.ReadAllBytesAsync(Path.Combine(fixture.Store.RunDirectory(runId), name), Token),
            await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task Nothing_is_downloaded_before_the_approval()
    {
        await using var fixture = new RunFixture();
        var runId = await RunCoordinatorDecisionTests.WaitingCliRunAsync(fixture);
        // Even a file that is there: the status decides (AK-7.2 of spec 001).
        await File.WriteAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile), "# Entwurf", Token);
        await using var web = new WebFactory(fixture);
        var client = web.CreateClient();

        foreach (var name in new[] { RunOutput.BriefingFile, RunOutput.CalendarFile, RunOutput.ReportFile })
        {
            using var response = await client.GetAsync($"/runs/{runId}/files/{name}", Token);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Theory]
    [InlineData(RunStatus.Rejected)]
    [InlineData(RunStatus.Failed)]
    [InlineData(RunStatus.Running)]
    public async Task Runs_that_were_not_approved_have_no_downloads(RunStatus status)
    {
        await using var fixture = new RunFixture();
        var runId = await SavedRuns.SaveAsync(fixture.Store, status);
        await File.WriteAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile), "# Briefing", Token);
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync($"/runs/{runId}/files/briefing.md", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("run.json")]
    [InlineData("approval.json")]
    [InlineData("run.lock")]
    [InlineData("checkpoints")]
    [InlineData("Briefing.md")]
    [InlineData("briefing.md.tmp")]
    [InlineData("..%2Frun.json")]
    [InlineData("%2e%2e%2frun.json")]
    [InlineData("..%5Crun.json")]
    public async Task Other_names_are_not_reachable(string name)
    {
        await using var fixture = new RunFixture();
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync($"/runs/{runId}/files/{name}", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("\"run_id\"", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nicht-da")]
    [InlineData("20261203-090000-abcd")]
    [InlineData("..")]
    public async Task Unknown_or_invalid_runs_have_no_files(string runId)
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync($"/runs/{runId}/files/briefing.md", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_missing_file_of_an_approved_run_is_not_found()
    {
        await using var fixture = new RunFixture();
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        File.Delete(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.CalendarFile));
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync($"/runs/{runId}/files/anreise.ics", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Seite nicht gefunden", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uploading_to_the_address_of_a_file_is_not_possible()
    {
        await using var fixture = new RunFixture();
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().PostAsync($"/runs/{runId}/files/briefing.md", new StringContent("x"), Token);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual("x", await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile), Token));
    }
}
