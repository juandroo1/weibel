using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>
/// The run assembly shared by CLI and web UI (spec 002, task 0.1): intake with fields, run id, MCP connections with
/// the rules of AK-8.3, start and resume, against the mocks without cost.
/// </summary>
[Collection(nameof(ActivityTests))]
public class RunLauncherTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly BriefingInput Input = new()
    {
        Date = "2026-12-08",
        Time = "10:00",
        From = "Muri bei Bern",
        Topic = "Ausbau Bahninfrastruktur",
    };

    private static RunLauncher Launcher(RunFixture fixture, params (string, string?)[] variables) =>
        new(fixture.Configuration(variables), new FixedTimeProvider(RunFixture.Now), RunFixture.Backends(), fixture.Http);

    private static BriefingRequest Valid(RunLauncher launcher) => Assert.IsType<BriefingRequest>(launcher.Validate(Input).Request);

    [Fact]
    public async Task Validate_uses_the_clock_of_the_launcher_and_names_the_fields()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture);

        var result = launcher.Validate(Input with { Date = "2026-12-02", From = "Bern", Topic = null });

        Assert.Null(result.Request);
        Assert.Equal([IntakeField.Date, IntakeField.Topic, IntakeField.From], result.FieldErrors.Select(error => error.Field));
        Assert.StartsWith("Der Termin 02.12.2026 10:00 liegt in der Vergangenheit", result.Errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_prepared_run_has_its_id_and_runs_until_the_approval()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture);

        await using var prepared = await launcher.PrepareAsync(Valid(launcher), "test.brief", Token);
        Assert.True(prepared.CanRun);
        Assert.Empty(prepared.Outages);
        Assert.Empty(await launcher.Store.ListAsync(Token));

        var result = await prepared.RunAsync(NoApprovalPrompt.Instance, Token);

        Assert.Equal(prepared.RunId, result.RunId);
        Assert.Equal(RunStatus.AwaitingApproval, result.Status);
        var record = Assert.Single(await launcher.Store.ListAsync(Token));
        Assert.Equal(prepared.RunId.Value, record.RunId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => prepared.RunAsync(NoApprovalPrompt.Instance, Token));
    }

    [Fact]
    public async Task Without_one_server_the_outage_is_named_and_the_run_goes_on()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture, ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        await using var prepared = await launcher.PrepareAsync(Valid(launcher), "test.brief", Token);

        var outage = Assert.Single(prepared.Outages);
        Assert.Equal(launcher.Configuration.McpSettings.Perron, outage.Server);
        Assert.EndsWith(".", outage.Reason, StringComparison.Ordinal);
        Assert.True(prepared.CanRun);
        var result = await prepared.RunAsync(NoApprovalPrompt.Instance, Token);
        Assert.Equal(RunStatus.AwaitingApproval, result.Status);
    }

    [Fact]
    public async Task Without_both_servers_there_is_no_run()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(
            fixture,
            ("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()),
            ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        await using (var prepared = await launcher.PrepareAsync(Valid(launcher), "test.brief", Token))
        {
            Assert.False(prepared.CanRun);
            Assert.Equal(2, prepared.Outages.Count);
            await Assert.ThrowsAsync<InvalidOperationException>(() => prepared.RunAsync(NoApprovalPrompt.Instance, Token));
        }

        Assert.Empty(await launcher.Store.ListAsync(Token));
    }

    [Fact]
    public async Task Resume_with_approval_writes_the_output()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture);
        RunResult waiting;
        await using (var prepared = await launcher.PrepareAsync(Valid(launcher), "test.brief", Token))
        {
            waiting = await prepared.RunAsync(NoApprovalPrompt.Instance, Token);
        }

        var result = await Launcher(fixture).ResumeAsync(waiting.RunId, new GivenApproval(ApprovalDecision.Approve()), "test.resume", Token);

        Assert.Equal(RunStatus.Approved, result.Status);
        Assert.Equal(["anreise.ics", "briefing.md", "run-report.json"], result.Outputs!.Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_spans_of_the_run_hang_under_the_root_span_and_the_caller_keeps_its_own()
    {
        await using var fixture = new RunFixture();
        using var recorder = new ActivityRecorder();
        var launcher = Launcher(fixture);

        await using (var prepared = await launcher.PrepareAsync(Valid(launcher), "test.brief", Token))
        {
            Assert.Null(System.Diagnostics.Activity.Current);
            await prepared.RunAsync(NoApprovalPrompt.Instance, Token);
            Assert.Null(System.Diagnostics.Activity.Current);
        }

        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "test.brief");
        Assert.Null(root.Parent);
        Assert.Equal(RunStatus.AwaitingApproval.ToString(), root.GetTagItem("weibel.run.status"));
        var names = recorder.Completed.Where(activity => activity.TraceId == root.TraceId).Select(activity => activity.DisplayName).ToList();
        foreach (var span in (string[])["invoke_workflow", "invoke_agent research", "invoke_agent travel", "invoke_agent author", "factcheck"])
        {
            Assert.Contains(names, name => name.StartsWith(span, StringComparison.Ordinal));
        }
    }
}
