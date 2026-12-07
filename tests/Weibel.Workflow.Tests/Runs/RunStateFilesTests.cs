using System.Text.Json;

using Weibel.Agents.Review;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>
/// What a second surface needs from a run (spec 002, task 0.2): the approval view on disk, cancellation, the lock per
/// run and where a run was started and decided. Against the mocks without cost.
/// </summary>
[Collection(nameof(ActivityTests))]
public class RunStateFilesTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RunLauncher Launcher(RunFixture fixture, AgentBackends? backends = null, RunSurface surface = RunSurface.Cli) =>
        new(fixture.Configuration(), new FixedTimeProvider(RunFixture.Now), backends ?? RunFixture.Backends(), fixture.Http, surface);

    private static async Task<RunResult> StartAsync(RunLauncher launcher, IApprovalPrompt prompt, CancellationToken cancellationToken, Action<RunProgress>? progress = null)
    {
        await using var prepared = await launcher.PrepareAsync(RunFixture.Request, "test.brief", cancellationToken);
        return await prepared.RunAsync(prompt, cancellationToken, progress);
    }

    private static JsonElement Report(RunFixture fixture, RunId runId) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.ReportFile))).RootElement;

    private static string RunJson(RunFixture fixture, RunId runId) => File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(runId), "run.json"));

    [Fact]
    public async Task A_waiting_run_keeps_its_view_with_the_open_defects_until_the_decision()
    {
        await using var fixture = new RunFixture();
        var review = FakeChatClient.Text(JsonSerializer.Serialize(new { issues = new[] { new { sentence = "S1", problem = "Die Quelle nennt die Funktion nicht.", severity = "major" } } }));
        var prompt = new ScriptedPrompt();
        var launcher = Launcher(fixture, RunFixture.Backends(reviewer: new FakeChatClient(review)));

        var waiting = await StartAsync(launcher, prompt, Token);

        Assert.Equal(RunStatus.AwaitingApproval, waiting.Status);
        var request = Assert.Single(prompt.Requests);
        var view = await fixture.Store.LoadApprovalAsync(waiting.RunId, Token);
        Assert.NotNull(view);
        Assert.Equal(request.Markdown, view.Markdown);
        Assert.False(view.Passed);
        Assert.Equal((0, 3, 0), (view.Rejections, view.MaxRejections, view.RemovedSentences));
        var issue = Assert.Single(view.OpenReviewIssues);
        Assert.Equal((RunFixture.Sentence, "Die Quelle nennt die Funktion nicht.", ReviewSeverity.Major), (issue.Sentence, issue.Problem, issue.Severity));
        Assert.Equal(RunFixture.Now, view.RequestedAt);
        Assert.Null(view.LastRejectionComment);

        var approved = await Launcher(fixture).ResumeAsync(waiting.RunId, new GivenApproval(ApprovalDecision.Approve()), "test.resume", Token);

        Assert.Equal(RunStatus.Approved, approved.Status);
        Assert.Null(await fixture.Store.LoadApprovalAsync(waiting.RunId, Token));
    }

    [Fact]
    public async Task A_rejection_replaces_the_view_with_the_next_version()
    {
        await using var fixture = new RunFixture();
        var waiting = await StartAsync(Launcher(fixture), NoApprovalPrompt.Instance, Token);

        await Launcher(fixture).ResumeAsync(waiting.RunId, new GivenApproval(ApprovalDecision.Reject("Bitte kürzer.")), "test.resume", Token);

        var view = await fixture.Store.LoadApprovalAsync(waiting.RunId, Token);
        Assert.Equal(1, view!.Rejections);
        Assert.True(view.Passed);
        Assert.Empty(view.OpenReviewIssues);
        Assert.Equal("Bitte kürzer.", view.LastRejectionComment);
    }

    [Fact]
    public async Task A_cancelled_run_ends_as_cancelled_without_output_and_is_not_continued()
    {
        await using var fixture = new RunFixture();
        using var recorder = new ActivityRecorder();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var result = await StartAsync(
            Launcher(fixture), new ScriptedPrompt(ApprovalChoice.Approve), cancellation.Token,
            progress => { if (progress.Step == RunStep.Research && progress.State == StepState.Started) { cancellation.Cancel(); } });

        Assert.Equal((RunStatus.Cancelled, BriefingRunner.Cancelled, 1), (result.Status, result.Message, result.ExitCode));
        var record = await fixture.Store.LoadAsync(result.RunId, Token);
        Assert.Equal((RunStatus.Cancelled, BriefingRunner.Cancelled), (record!.Status, record.Message));
        Assert.Contains("\"status\": \"cancelled\"", RunJson(fixture, result.RunId), StringComparison.Ordinal);
        Assert.Equal("abgebrochen", RunStatusText.German(RunStatus.Cancelled));
        Assert.All(new[] { RunOutput.BriefingFile, RunOutput.CalendarFile, RunOutput.ReportFile, RunStore.ApprovalFile }, file =>
            Assert.False(File.Exists(Path.Combine(fixture.Store.RunDirectory(result.RunId), file))));
        Assert.True(fixture.Store.CheckpointDirectory(result.RunId).Exists);
        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "test.brief");
        Assert.Equal(System.Diagnostics.ActivityStatusCode.Error, root.Status);

        var resumed = await Launcher(fixture).ResumeAsync(result.RunId, new GivenApproval(ApprovalDecision.Approve()), "test.resume", Token);

        Assert.Equal((RunStatus.Failed, $"Lauf {result.RunId} wurde abgebrochen; ein Fortsetzen ist nicht vorgesehen."), (resumed.Status, resumed.Message));
    }

    [Fact]
    public async Task The_lock_of_a_run_is_exclusive_until_it_is_released()
    {
        await using var fixture = new RunFixture();
        var runId = RunId.New(new FixedTimeProvider(RunFixture.Now));

        Assert.False(fixture.Store.IsLocked(runId));
        using (var first = fixture.Store.TryLock(runId))
        {
            Assert.NotNull(first);
            Assert.Null(fixture.Store.TryLock(runId));
            Assert.True(fixture.Store.IsLocked(runId));
        }

        Assert.False(fixture.Store.IsLocked(runId));
        using var again = fixture.Store.TryLock(runId);
        Assert.NotNull(again);
    }

    [Fact]
    public async Task A_run_held_elsewhere_is_neither_continued_nor_changed()
    {
        await using var fixture = new RunFixture();
        var waiting = await StartAsync(Launcher(fixture), NoApprovalPrompt.Instance, Token);
        var before = RunJson(fixture, waiting.RunId);

        RunResult result;
        using (fixture.Store.TryLock(waiting.RunId))
        {
            result = await Launcher(fixture).ResumeAsync(waiting.RunId, new GivenApproval(ApprovalDecision.Approve()), "test.resume", Token);
        }

        Assert.Equal((RunStatus.Failed, $"Lauf {waiting.RunId} wird gerade an anderer Stelle ausgeführt."), (result.Status, result.Message));
        Assert.Equal(before, RunJson(fixture, waiting.RunId));
        Assert.NotNull(await fixture.Store.LoadApprovalAsync(waiting.RunId, Token));
        Assert.False(fixture.Store.IsLocked(waiting.RunId));
    }

    [Fact]
    public async Task Origin_and_approvals_name_where_they_happened()
    {
        await using var fixture = new RunFixture();
        using var recorder = new ActivityRecorder();
        var waiting = await StartAsync(Launcher(fixture), NoApprovalPrompt.Instance, Token);
        Assert.Equal(RunSurface.Cli, (await fixture.Store.LoadAsync(waiting.RunId, Token))!.Origin);

        var web = Launcher(fixture, surface: RunSurface.Web);
        await web.ResumeAsync(waiting.RunId, new GivenApproval(ApprovalDecision.Reject("Bitte kürzer.")), "test.resume", Token);
        var result = await Launcher(fixture).ResumeAsync(waiting.RunId, new GivenApproval(ApprovalDecision.Approve()), "test.resume", Token);

        Assert.Equal(RunStatus.Approved, result.Status);
        var report = Report(fixture, result.RunId);
        Assert.Equal("cli", report.GetProperty("origin").GetString());
        Assert.Equal(["web", "cli"], report.GetProperty("approvals").EnumerateArray().Select(approval => approval.GetProperty("via").GetString()));
        Assert.Contains(recorder.Completed, activity => activity.DisplayName == "test.resume" && (string?)activity.GetTagItem("weibel.surface") == "web");
        Assert.Contains(recorder.Completed, activity => activity.DisplayName == "approval.decision" && (string?)activity.GetTagItem("weibel.approval.via") == "web");

        var started = await StartAsync(web, NoApprovalPrompt.Instance, Token);
        Assert.Contains("\"origin\": \"web\"", RunJson(fixture, started.RunId), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Old_run_files_without_origin_are_read_as_cli()
    {
        await using var fixture = new RunFixture();
        var waiting = await StartAsync(Launcher(fixture), NoApprovalPrompt.Instance, Token);
        var path = Path.Combine(fixture.Store.RunDirectory(waiting.RunId), "run.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.True(json.Remove("origin"));
        File.WriteAllText(path, json.ToJsonString());

        var record = await fixture.Store.LoadAsync(waiting.RunId, Token);

        Assert.Equal(RunSurface.Cli, record!.Origin);
    }
}
