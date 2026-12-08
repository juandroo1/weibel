using System.Text.Json;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Weibel.Core.Llm;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Health;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Runs of the web UI in the background (spec 002, task 1.2) with fake models and the mocks, without cost.</summary>
public sealed class RunCoordinatorTests
{
    internal static readonly BriefingInput Input = new()
    {
        Date = "2026-12-08",
        Time = "10:00",
        From = "Muri bei Bern",
        Topic = "Ausbau Bahninfrastruktur",
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    internal static RunCoordinator Coordinator(RunFixture fixture, AgentBackends? backends = null, params (string Name, string? Value)[] variables) =>
        Coordinator(fixture, FakeModelReadiness.Ready(), backends, variables);

    internal static RunCoordinator Coordinator(RunFixture fixture, LlmReadiness model, AgentBackends? backends = null, params (string Name, string? Value)[] variables)
    {
        var clock = new FixedTimeProvider(RunFixture.Now);
        var launcher = new RunLauncher(fixture.Configuration(variables), clock, backends ?? RunFixture.Backends(), fixture.Http, RunSurface.Web);
        var settings = WebSettings.Load(TestConfiguration.From(fixture.Variables(variables)), inContainer: false);
        return new RunCoordinator(launcher, settings, new LlmStatus(model, clock), clock, NullLogger<RunCoordinator>.Instance);
    }

    /// <summary>Backends whose author waits at the gate: the run stays active until the gate opens or it is cancelled.</summary>
    internal static AgentBackends Waiting(GateChatClient gate) => RunFixture.Backends() with { Author = gate };

    internal static async Task<RunView> EndOf(RunCoordinator coordinator, RunId runId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            if (coordinator.Get(runId) is { IsActive: false } view)
            {
                return view;
            }

            await Task.Delay(20, Token);
        }

        throw new TimeoutException($"Lauf {runId} endet nicht.");
    }

    internal static async Task UntilAuthorStarted(RunCoordinator coordinator, RunId runId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (coordinator.Get(runId)?.Steps.GetValueOrDefault(RunStep.Author) is not { State: StepState.Started })
        {
            Assert.True(DateTime.UtcNow < deadline, "Der Autor beginnt nicht.");
            await Task.Delay(20, Token);
        }
    }

    [Fact]
    public async Task A_run_works_in_the_background_until_it_waits_for_approval_and_reports_its_steps()
    {
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(fixture);

        var start = await coordinator.StartAsync(Input, Token);

        Assert.Equal(StartOutcome.Started, start.Outcome);
        var runId = Assert.IsType<RunId>(start.RunId);
        var views = new List<RunView>();
        using (coordinator.Subscribe(runId, views.Add))
        {
            var end = await EndOf(coordinator, runId);

            Assert.Equal(RunStatus.AwaitingApproval, end.Result!.Status);
            Assert.Equal(StepState.Completed, end.Steps[RunStep.Research].State);
            Assert.Equal(StepState.Completed, end.Steps[RunStep.Travel].State);
            Assert.Equal(StepState.Completed, end.Steps[RunStep.Author].State);
            Assert.Equal(StepState.Completed, end.Steps[RunStep.FactCheck].State);
            Assert.Equal(StepState.Started, end.Steps[RunStep.Approval].State);
            Assert.True(end.Usage.LlmCalls > 0);
            Assert.Equal("Ausbau Bahninfrastruktur", end.Subject);
        }

        Assert.NotEmpty(views);
        Assert.Empty(coordinator.ActiveRuns);
        var record = Assert.IsType<RunRecord>(await fixture.Store.LoadAsync(runId, Token));
        Assert.Equal(RunSurface.Web, record.Origin);
        Assert.Equal(RunStatus.AwaitingApproval, record.Status);
    }

    [Fact]
    public async Task An_invalid_input_starts_nothing_and_names_the_fields()
    {
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(fixture);

        var start = await coordinator.StartAsync(Input with { From = "Bern", Topic = null }, Token);

        Assert.Equal(StartOutcome.Invalid, start.Outcome);
        Assert.Equal([IntakeField.Topic, IntakeField.From], start.Errors!.Select(error => error.Field));
        Assert.Empty(await fixture.Store.ListAsync(Token));
    }

    [Fact]
    public async Task Without_both_servers_no_run_is_created()
    {
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(
            fixture,
            null,
            ("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()),
            ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        var start = await coordinator.StartAsync(Input, Token);

        Assert.Equal(StartOutcome.NoServer, start.Outcome);
        Assert.Equal(2, start.Outages!.Count);
        Assert.Empty(await fixture.Store.ListAsync(Token));
        Assert.Empty(coordinator.ActiveRuns);
    }

    [Fact]
    public async Task Without_a_ready_model_no_run_is_created()
    {
        // Spec 003, AK-6.2: second safeguard behind the form.
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(fixture, FakeModelReadiness.MissingInContainer());

        var start = await coordinator.StartAsync(Input, Token);

        Assert.Equal(StartOutcome.NoModel, start.Outcome);
        Assert.Equal(LlmReadiness.ContainerMessage, start.Message);
        Assert.Null(start.RunId);
        Assert.Empty(await fixture.Store.ListAsync(Token));
        Assert.Empty(coordinator.ActiveRuns);
    }

    [Fact]
    public async Task An_invalid_input_is_rejected_before_the_model_is_checked()
    {
        await using var fixture = new RunFixture();
        var runner = FakeVersionRunner.Missing();
        using var coordinator = Coordinator(fixture, new LlmReadiness(new(), inContainer: true, runner));

        var start = await coordinator.StartAsync(Input with { From = "" }, Token);

        Assert.Equal(StartOutcome.Invalid, start.Outcome);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task Only_the_allowed_number_of_runs_works_and_the_busy_answer_names_the_active_run()
    {
        await using var fixture = new RunFixture();
        var gate = new GateChatClient(RunFixture.Author());
        using var coordinator = Coordinator(fixture, Waiting(gate));
        var changes = 0;
        coordinator.ActiveRunsChanged += () => Interlocked.Increment(ref changes);

        var first = await coordinator.StartAsync(Input, Token);
        var second = await coordinator.StartAsync(Input, Token);

        Assert.Equal(StartOutcome.Started, first.Outcome);
        Assert.Equal(StartOutcome.Busy, second.Outcome);
        Assert.Equal(first.RunId, second.ActiveRun);
        Assert.Equal([first.RunId!], coordinator.ActiveRuns);

        gate.Open();
        await EndOf(coordinator, first.RunId!);

        Assert.Equal(2, changes);
        var third = await coordinator.StartAsync(Input, Token);
        Assert.Equal(StartOutcome.Started, third.Outcome);
        await EndOf(coordinator, third.RunId!);
    }

    [Fact]
    public async Task A_cancelled_run_ends_as_cancelled_without_output_and_keeps_its_checkpoint()
    {
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(fixture, Waiting(new GateChatClient(RunFixture.Author())));
        var runId = (await coordinator.StartAsync(Input, Token)).RunId!;
        await UntilAuthorStarted(coordinator, runId);

        Assert.True(coordinator.Cancel(runId));
        var end = await EndOf(coordinator, runId);

        Assert.Equal(RunStatus.Cancelled, end.Result!.Status);
        Assert.Equal(BriefingRunner.Cancelled, end.Result.Message);
        var record = Assert.IsType<RunRecord>(await fixture.Store.LoadAsync(runId, Token));
        Assert.Equal(RunStatus.Cancelled, record.Status);
        Assert.True(fixture.Store.CheckpointDirectory(runId).Exists);
        Assert.Empty(Directory.GetFiles(fixture.Store.RunDirectory(runId), "*.md"));
        Assert.Empty(Directory.GetFiles(fixture.Store.RunDirectory(runId), "*.ics"));
        Assert.False(coordinator.Cancel(runId));
    }

    [Fact]
    public async Task A_run_over_budget_ends_with_the_message_of_the_budget()
    {
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(fixture, null, ("WEIBEL_BUDGET_MAX_LLM_CALLS", "1"));
        var runId = (await coordinator.StartAsync(Input, Token)).RunId!;

        var end = await EndOf(coordinator, runId);

        Assert.Equal(RunStatus.BudgetExceeded, end.Result!.Status);
        Assert.False(string.IsNullOrWhiteSpace(end.Result.Message));
        Assert.Equal(end.Result.Message, (await fixture.Store.LoadAsync(runId, Token))!.Message);
    }

    [Fact]
    public async Task Shutting_down_cancels_the_active_runs_with_a_note_and_accepts_no_new_one()
    {
        await using var fixture = new RunFixture();
        using var coordinator = Coordinator(fixture, Waiting(new GateChatClient(RunFixture.Author())));
        var runId = (await coordinator.StartAsync(Input, Token)).RunId!;
        await UntilAuthorStarted(coordinator, runId);

        await coordinator.StopAsync(Token);

        var end = coordinator.Get(runId)!;
        Assert.Equal(RunStatus.Cancelled, end.Result!.Status);
        Assert.Equal(RunCoordinator.ShutdownMessage, end.Result.Message);
        var record = (await fixture.Store.LoadAsync(runId, Token))!;
        Assert.Equal(RunStatus.Cancelled, record.Status);
        Assert.Equal(RunCoordinator.ShutdownMessage, record.Message);
        Assert.Equal(StartOutcome.Busy, (await coordinator.StartAsync(Input, Token)).Outcome);
    }

    [Fact]
    public async Task A_failing_or_removed_subscriber_does_not_disturb_the_run()
    {
        await using var fixture = new RunFixture();
        var gate = new GateChatClient(RunFixture.Author());
        using var coordinator = Coordinator(fixture, Waiting(gate));
        var runId = (await coordinator.StartAsync(Input, Token)).RunId!;
        var removed = 0;
        var subscription = coordinator.Subscribe(runId, _ => Interlocked.Increment(ref removed));
        using var failing = coordinator.Subscribe(runId, _ => throw new InvalidOperationException("Seite weg"));
        await UntilAuthorStarted(coordinator, runId);

        subscription.Dispose();
        var before = Volatile.Read(ref removed);
        gate.Open();
        var end = await EndOf(coordinator, runId);

        Assert.Equal(RunStatus.AwaitingApproval, end.Result!.Status);
        Assert.Equal(before, Volatile.Read(ref removed));
    }
}

/// <summary>Decisions in the browser (spec 002, task 1.3, AK-3.3, AK-3.5, AK-3.6) with fake models and the mocks.</summary>
public sealed class RunCoordinatorDecisionTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RunLauncher Cli(RunFixture fixture) =>
        new(fixture.Configuration(), new FixedTimeProvider(RunFixture.Now), RunFixture.Backends(), fixture.Http, RunSurface.Cli);

    /// <summary>A run of the CLI that chose «later»: it waits for approval and nobody holds it.</summary>
    internal static async Task<RunId> WaitingCliRunAsync(RunFixture fixture)
    {
        await using var prepared = await Cli(fixture).PrepareAsync(RunFixture.Request, "weibel.brief", Token);
        var result = await prepared.RunAsync(NoApprovalPrompt.Instance, Token);
        Assert.Equal(RunStatus.AwaitingApproval, result.Status);
        return prepared.RunId;
    }

    /// <summary>A run of the CLI, approved in the CLI: its output is written (AK-4.2).</summary>
    internal static async Task<RunId> ApprovedCliRunAsync(RunFixture fixture)
    {
        var runId = await WaitingCliRunAsync(fixture);
        var result = await Cli(fixture).ResumeAsync(runId, new GivenApproval(ApprovalDecision.Approve()), "weibel.resume", Token);
        Assert.Equal(RunStatus.Approved, result.Status);
        return runId;
    }

    private static async Task<RunId> WaitingWebRunAsync(RunCoordinator coordinator)
    {
        var runId = (await coordinator.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;
        Assert.Equal(RunStatus.AwaitingApproval, (await RunCoordinatorTests.EndOf(coordinator, runId)).Result!.Status);
        return runId;
    }

    private static string[] Vias(RunFixture fixture, RunId runId)
    {
        using var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.ReportFile)));
        return [.. report.RootElement.GetProperty("approvals").EnumerateArray().Select(approval => approval.GetProperty("via").GetString()!)];
    }

    [Fact]
    public async Task Approving_continues_the_run_and_writes_the_output()
    {
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture);
        var runId = await WaitingWebRunAsync(coordinator);
        Assert.NotNull(await fixture.Store.LoadApprovalAsync(runId, Token));

        var decided = await coordinator.DecideAsync(runId, ApprovalDecision.Approve(), Token);

        Assert.Equal(DecideOutcome.Started, decided.Outcome);
        var end = await RunCoordinatorTests.EndOf(coordinator, runId);
        Assert.Equal(RunStatus.Approved, end.Result!.Status);
        Assert.True(end.Resumed);
        Assert.Equal(StepState.Completed, end.Steps[RunStep.Output].State);
        Assert.False(end.Steps.ContainsKey(RunStep.Research));
        var directory = fixture.Store.RunDirectory(runId);
        Assert.True(File.Exists(Path.Combine(directory, RunOutput.BriefingFile)));
        Assert.True(File.Exists(Path.Combine(directory, RunOutput.CalendarFile)));
        Assert.Null(await fixture.Store.LoadApprovalAsync(runId, Token));
        Assert.Equal(["web"], Vias(fixture, runId));
    }

    [Fact]
    public async Task A_rejection_needs_a_comment_and_brings_the_run_back_with_a_new_version()
    {
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture);
        var runId = await WaitingWebRunAsync(coordinator);

        var empty = await coordinator.DecideAsync(runId, ApprovalDecision.Reject("  "), Token);
        Assert.Equal(DecideOutcome.Invalid, empty.Outcome);
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(runId, Token))!.Status);

        var views = new List<RunView>();
        using var subscription = coordinator.Subscribe(runId, views.Add);
        var decided = await coordinator.DecideAsync(runId, ApprovalDecision.Reject("Bitte die Position des Bundesrats ergänzen."), Token);

        Assert.Equal(DecideOutcome.Started, decided.Outcome);
        var end = await RunCoordinatorTests.EndOf(coordinator, runId);
        Assert.Equal(RunStatus.AwaitingApproval, end.Result!.Status);
        Assert.Equal(new StepView(RunStep.Author, StepState.Completed, 1, 0), end.Steps[RunStep.Author]);
        Assert.Equal(1, end.Steps[RunStep.FactCheck].Version);
        Assert.Contains(views, view => view.IsActive && view.Steps.GetValueOrDefault(RunStep.Author) is { State: StepState.Started });
        Assert.Equal(1, (await fixture.Store.LoadAsync(runId, Token))!.Rejections);
        Assert.Equal(1, (await fixture.Store.LoadApprovalAsync(runId, Token))!.Rejections);
        Assert.False(File.Exists(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile)));
    }

    [Fact]
    public async Task After_the_last_allowed_rejection_the_run_ends_rejected_without_output()
    {
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture);
        var runId = await WaitingWebRunAsync(coordinator);

        RunView end = null!;
        for (var rejection = 1; rejection <= 3; rejection++)
        {
            Assert.Equal(DecideOutcome.Started, (await coordinator.DecideAsync(runId, ApprovalDecision.Reject($"Ablehnung {rejection}"), Token)).Outcome);
            end = await RunCoordinatorTests.EndOf(coordinator, runId);
        }

        Assert.Equal(RunStatus.Rejected, end.Result!.Status);
        Assert.False(File.Exists(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile)));
        Assert.Equal(DecideOutcome.NotWaiting, (await coordinator.DecideAsync(runId, ApprovalDecision.Approve(), Token)).Outcome);
    }

    [Fact]
    public async Task A_run_that_does_not_wait_or_that_another_place_holds_is_not_continued()
    {
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture);

        Assert.Equal(DecideOutcome.NotWaiting, (await coordinator.DecideAsync(RunId.New(TimeProvider.System), ApprovalDecision.Approve(), Token)).Outcome);

        var runId = await WaitingCliRunAsync(fixture);
        var before = await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), "run.json"), Token);
        using (fixture.Store.TryLock(runId))
        {
            var locked = await coordinator.DecideAsync(runId, ApprovalDecision.Approve(), Token);

            Assert.Equal(DecideOutcome.Locked, locked.Outcome);
            Assert.Equal($"Lauf {runId} wird gerade an anderer Stelle ausgeführt.", locked.Message);
        }

        Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), "run.json"), Token));
        Assert.Null(coordinator.Get(runId));
    }

    [Fact]
    public async Task While_the_allowed_number_of_runs_works_a_decision_waits()
    {
        await using var fixture = new RunFixture();
        var gate = new GateChatClient(RunFixture.Author());
        using var coordinator = RunCoordinatorTests.Coordinator(fixture, RunCoordinatorTests.Waiting(gate));
        var waiting = await WaitingCliRunAsync(fixture);
        var active = (await coordinator.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;

        var busy = await coordinator.DecideAsync(waiting, ApprovalDecision.Approve(), Token);

        Assert.Equal(DecideOutcome.Busy, busy.Outcome);
        Assert.Equal(active, busy.ActiveRun);
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(waiting, Token))!.Status);
        gate.Open();
        await RunCoordinatorTests.EndOf(coordinator, active);
    }

    [Fact]
    public async Task A_run_of_the_cli_can_be_approved_in_the_browser_and_one_of_the_browser_in_the_cli()
    {
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture);

        var cliRun = await WaitingCliRunAsync(fixture);
        Assert.Equal(DecideOutcome.Started, (await coordinator.DecideAsync(cliRun, ApprovalDecision.Approve(), Token)).Outcome);
        Assert.Equal(RunStatus.Approved, (await RunCoordinatorTests.EndOf(coordinator, cliRun)).Result!.Status);
        Assert.Equal(RunSurface.Cli, (await fixture.Store.LoadAsync(cliRun, Token))!.Origin);
        Assert.Equal(["web"], Vias(fixture, cliRun));

        var webRun = await WaitingWebRunAsync(coordinator);
        var resumed = await Cli(fixture).ResumeAsync(webRun, new GivenApproval(ApprovalDecision.Approve()), "weibel.resume", Token);
        Assert.Equal(RunStatus.Approved, resumed.Status);
        Assert.Equal(RunSurface.Web, (await fixture.Store.LoadAsync(webRun, Token))!.Origin);
        Assert.Equal(["cli"], Vias(fixture, webRun));
    }
}

/// <summary>Spans of start and cancel in the trace of the run (spec 002, AK-6.1); alone, so no other test adds spans.</summary>
[Collection(nameof(ActivityTests))]
public sealed class RunCoordinatorSpanTests
{
    [Fact]
    public async Task Start_and_cancel_are_spans_in_the_trace_of_the_run()
    {
        var token = TestContext.Current.CancellationToken;
        using var recorder = new ActivityRecorder();
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture, RunCoordinatorTests.Waiting(new GateChatClient(RunFixture.Author())));

        var runId = (await coordinator.StartAsync(RunCoordinatorTests.Input, token)).RunId!;
        await RunCoordinatorTests.UntilAuthorStarted(coordinator, runId);
        coordinator.Cancel(runId);
        var end = await RunCoordinatorTests.EndOf(coordinator, runId);

        var start = Assert.Single(recorder.Completed, activity => activity.OperationName == RunCoordinator.StartSpan);
        var cancel = Assert.Single(recorder.Completed, activity => activity.OperationName == RunCoordinator.CancelSpan);
        Assert.Null(start.Parent);
        Assert.Equal(default, start.ParentSpanId);
        Assert.Equal(end.TraceId, start.TraceId.ToString());
        Assert.Equal(start.TraceId, cancel.TraceId);
        Assert.Equal(start.SpanId, cancel.ParentSpanId);
        Assert.Equal(runId.Value, cancel.GetTagItem("weibel.run_id"));
        Assert.Contains(recorder.Completed, activity => activity.TraceId == start.TraceId && activity.OperationName.StartsWith("research", StringComparison.Ordinal));
    }
}

/// <summary>The decision is the root of the continued run's trace (spec 002, AK-6.1); alone, so no other test adds spans.</summary>
[Collection(nameof(ActivityTests))]
public sealed class RunCoordinatorResumeSpanTests
{
    [Fact]
    public async Task A_decision_is_the_root_span_of_the_continued_run()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fixture = new RunFixture();
        using var coordinator = RunCoordinatorTests.Coordinator(fixture);
        var runId = await RunCoordinatorDecisionTests.WaitingCliRunAsync(fixture);
        using var recorder = new ActivityRecorder();

        await coordinator.DecideAsync(runId, ApprovalDecision.Reject("Bitte kürzer."), token);
        var end = await RunCoordinatorTests.EndOf(coordinator, runId);

        var root = Assert.Single(recorder.Completed, activity => activity.OperationName == RunCoordinator.ResumeSpan);
        Assert.Equal(default, root.ParentSpanId);
        Assert.Equal(end.TraceId, root.TraceId.ToString());
        Assert.Equal(runId.Value, root.GetTagItem("weibel.run_id"));
        var resume = Assert.Single(recorder.Completed, activity => activity.OperationName == "weibel.resume");
        Assert.Equal(root.SpanId, resume.ParentSpanId);
        Assert.Contains(recorder.Completed, activity => activity.TraceId == root.TraceId && activity.OperationName.StartsWith("author", StringComparison.Ordinal));
        Assert.Contains(root.TraceId.ToString(), (await fixture.Store.LoadAsync(runId, token))!.TraceIds);
    }
}

/// <summary>Chat client that answers only while its gate is open; cancellation ends the wait.</summary>
internal sealed class GateChatClient(IChatClient inner) : IChatClient
{
    private TaskCompletionSource open = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Open() => open.TrySetResult();

    /// <summary>Holds the next answers again, e.g. the rewrite after a rejection.</summary>
    public void Close() => open = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        await open.Task.WaitAsync(cancellationToken);
        return await inner.GetResponseAsync(messages, options, cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => inner.GetService(serviceType, serviceKey);

    public void Dispose() => inner.Dispose();
}
