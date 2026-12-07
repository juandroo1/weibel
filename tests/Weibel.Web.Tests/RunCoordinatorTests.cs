using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Intake;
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

    internal static RunCoordinator Coordinator(RunFixture fixture, AgentBackends? backends = null, params (string Name, string? Value)[] variables)
    {
        var clock = new FixedTimeProvider(RunFixture.Now);
        var launcher = new RunLauncher(fixture.Configuration(variables), clock, backends ?? RunFixture.Backends(), fixture.Http, RunSurface.Web);
        var settings = WebSettings.Load(TestConfiguration.From(fixture.Variables(variables)), inContainer: false);
        return new RunCoordinator(launcher, settings, clock, NullLogger<RunCoordinator>.Instance);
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

/// <summary>Chat client that answers only once its gate is open; cancellation ends the wait.</summary>
internal sealed class GateChatClient(IChatClient inner) : IChatClient
{
    private readonly TaskCompletionSource open = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Open() => open.TrySetResult();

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
