using System.Diagnostics;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Web.Hosting;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Runs;

public enum StartOutcome
{
    Started,

    /// <summary>The intake rejected the input; <see cref="StartResult.Errors"/> per field.</summary>
    Invalid,

    /// <summary>The allowed number of runs is working (AK-1.5); <see cref="StartResult.ActiveRun"/> names one.</summary>
    Busy,

    /// <summary>Neither MCP server could be connected (AK-8.3 of spec 001); no run was created.</summary>
    NoServer,
}

/// <summary>What <see cref="RunCoordinator.StartAsync"/> did.</summary>
public sealed record StartResult(
    StartOutcome Outcome,
    RunId? RunId = null,
    IReadOnlyList<IntakeError>? Errors = null,
    RunId? ActiveRun = null,
    IReadOnlyList<ServerOutage>? Outages = null);

/// <summary>Last reported state of one step, with the version and round it belongs to.</summary>
public sealed record StepView(RunStep Step, StepState State, int Version, int Round);

/// <summary>A run of this process as the run page shows it (spec 002, AK-2.1 to AK-2.5): a snapshot.</summary>
public sealed record RunView(
    RunId RunId,
    string Subject,
    DateTimeOffset Appointment,
    DateTimeOffset StartedAt,
    IReadOnlyDictionary<RunStep, StepView> Steps,
    BudgetUsage Usage,
    IReadOnlyList<ServerOutage> Outages,
    string? TraceId,
    RunResult? Result,
    DateTimeOffset? EndedAt)
{
    /// <summary>Still working in this process.</summary>
    public bool IsActive => Result is null;
}

/// <summary>
/// Runs of the web UI in the background (plan.md of spec 002, section 4): starts them through the
/// <see cref="RunLauncher"/>, keeps their progress for the pages, limits how many work at once, cancels them on
/// request and when the web UI shuts down. A run does not belong to a browser session (AK-2.3).
/// </summary>
public sealed partial class RunCoordinator(RunLauncher launcher, WebSettings settings, TimeProvider clock, ILogger<RunCoordinator> logger)
    : IHostedService, IDisposable
{
    public const string StartSpan = "weibel.web.start";
    public const string CancelSpan = "weibel.web.cancel";
    public const string ShutdownMessage = "Abgebrochen: Web-UI beendet.";

    /// <summary>Ended runs kept in memory for their pages; older ones are read from run.json.</summary>
    public const int KeptEndedRuns = 50;

    private static readonly BudgetUsage NoUsage = new(0, 0, 0, 0, false);

    private readonly Lock gate = new();
    private readonly Dictionary<RunId, Entry> runs = [];
    private readonly CancellationTokenSource lifetime = new();
    private int reserved;
    private bool stopping;
    private bool disposed;

    /// <summary>Raised when a run starts or ends, so that the form can update its limit (AK-1.5).</summary>
    public event Action? ActiveRunsChanged;

    public int MaxActiveRuns => settings.Web.MaxActiveRuns;

    /// <summary>The runs working in this process, oldest first.</summary>
    public IReadOnlyList<RunId> ActiveRuns
    {
        get
        {
            lock (gate)
            {
                return [.. runs.Values.Where(entry => entry.Result is null).OrderBy(entry => entry.StartedAt).Select(entry => entry.RunId)];
            }
        }
    }

    /// <summary>The view of a run of this process, or null if this process does not know it (CLI, older runs).</summary>
    public RunView? Get(RunId runId)
    {
        ArgumentNullException.ThrowIfNull(runId);
        lock (gate)
        {
            return runs.TryGetValue(runId, out var entry) ? entry.View() : null;
        }
    }

    /// <summary>Calls <paramref name="callback"/> with a new view after every change of the run until disposed.</summary>
    public IDisposable Subscribe(RunId runId, Action<RunView> callback)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(callback);
        lock (gate)
        {
            if (!runs.TryGetValue(runId, out var entry))
            {
                return Subscription.None;
            }

            entry.Subscribers.Add(callback);
            return new Subscription(() =>
            {
                lock (gate)
                {
                    entry.Subscribers.Remove(callback);
                }
            });
        }
    }

    /// <summary>
    /// Checks the input, takes a place among the active runs, connects the MCP servers and starts the run in the
    /// background with the approval set to «later». Returns as soon as the run has its id.
    /// </summary>
    public async Task<StartResult> StartAsync(BriefingInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var intake = launcher.Validate(input);
        if (!intake.IsValid)
        {
            return new StartResult(StartOutcome.Invalid, Errors: intake.FieldErrors);
        }

        lock (gate)
        {
            var active = runs.Values.Where(entry => entry.Result is null).OrderBy(entry => entry.StartedAt).ToList();
            if (stopping || active.Count + reserved >= MaxActiveRuns)
            {
                return new StartResult(StartOutcome.Busy, ActiveRun: active.FirstOrDefault()?.RunId);
            }

            reserved++;
        }

        var released = false;
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.Token);

            // The run is its own trace (as weibel.brief), not a child of the browser event that started it.
            var previous = Activity.Current;
            Activity.Current = null;
            PreparedRun prepared;
            try
            {
                prepared = await launcher.PrepareAsync(intake.Request!, StartSpan, linked.Token);
            }
            finally
            {
                Activity.Current = previous;
            }

            if (!prepared.CanRun)
            {
                var outages = prepared.Outages;
                await prepared.DisposeAsync();
                LogNoServer(logger);
                return new StartResult(StartOutcome.NoServer, Outages: outages);
            }

            var entry = new Entry(prepared, clock.GetUtcNow());
            lock (gate)
            {
                runs.Add(entry.RunId, entry);
                reserved--;
                released = true;
                Trim();
                entry.Work = Task.Run(() => ExecuteAsync(entry, prepared), CancellationToken.None);
            }

            LogStarted(logger, entry.RunId.Value);
            ActiveRunsChanged?.Invoke();
            return new StartResult(StartOutcome.Started, RunId: entry.RunId);
        }
        finally
        {
            if (!released)
            {
                lock (gate)
                {
                    reserved--;
                }
            }
        }
    }

    /// <summary>Cancels a run of this process (AK-2.4): a span in its trace, then its token. False if not active here.</summary>
    public bool Cancel(RunId runId)
    {
        ArgumentNullException.ThrowIfNull(runId);
        Entry? entry;
        lock (gate)
        {
            if (!runs.TryGetValue(runId, out entry) || entry.Result is not null)
            {
                return false;
            }
        }

        using (var span = WeibelTelemetry.Source.StartActivity(CancelSpan, ActivityKind.Internal, entry.Context ?? default))
        {
            span?.SetTag("weibel.run_id", runId.Value);
            span?.SetTag("weibel.surface", "web");
            entry.Cancellation.Cancel();
        }

        LogCancelRequested(logger, runId.Value);
        return true;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Shutdown of the web UI: cancels every active run and waits until each has saved its status.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        List<Entry> active;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            stopping = true;
            active = [.. runs.Values.Where(entry => entry.Result is null)];
            foreach (var entry in active)
            {
                entry.ShuttingDown = true;
            }
        }

        foreach (var entry in active)
        {
            entry.Cancellation.Cancel();
        }

        lifetime.Cancel();
        try
        {
            await Task.WhenAll(active.Select(entry => entry.Work ?? Task.CompletedTask)).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogShutdownTimeout(logger, active.Count);
        }
    }

    private async Task ExecuteAsync(Entry entry, PreparedRun prepared)
    {
        RunResult result;
        await using (prepared)
        {
            try
            {
                result = await prepared.RunAsync(NoApprovalPrompt.Instance, entry.Cancellation.Token, progress => Report(entry, progress));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // The runner saves errors itself; this only happens if it could not, e.g. a locked run directory.
                LogUnexpected(logger, entry.RunId.Value, exception.GetType().Name);
                result = new RunResult(entry.RunId, RunStatus.Failed, exception.Message);
            }
        }

        if (entry.ShuttingDown && result.Status == RunStatus.Cancelled)
        {
            result = result with { Message = ShutdownMessage };
            try
            {
                if (await launcher.Store.LoadAsync(entry.RunId, CancellationToken.None) is { } record)
                {
                    await launcher.Store.SaveAsync(record with { Message = ShutdownMessage, UpdatedAt = clock.GetUtcNow() }, CancellationToken.None);
                }
            }
            catch (IOException exception)
            {
                LogUnexpected(logger, entry.RunId.Value, exception.GetType().Name);
            }
        }

        lock (gate)
        {
            entry.Result = result;
            entry.EndedAt = clock.GetUtcNow();
        }

        LogEnded(logger, entry.RunId.Value, result.Status);
        Notify(entry);
        ActiveRunsChanged?.Invoke();
    }

    private void Report(Entry entry, RunProgress progress)
    {
        lock (gate)
        {
            entry.Usage = progress.Usage;
            if (progress.Step != RunStep.LlmCall)
            {
                entry.Steps[progress.Step] = new StepView(progress.Step, progress.State, progress.Version, progress.Round);
            }
        }

        Notify(entry);
    }

    private void Notify(Entry entry)
    {
        RunView view;
        Action<RunView>[] subscribers;
        lock (gate)
        {
            view = entry.View();
            subscribers = [.. entry.Subscribers];
        }

        foreach (var subscriber in subscribers)
        {
            try
            {
                subscriber(view);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // A page that went away must not stop the run.
                LogSubscriberFailed(logger, entry.RunId.Value, exception.GetType().Name);
            }
        }
    }

    /// <summary>Forgets the oldest ended runs beyond <see cref="KeptEndedRuns"/>; called under the lock.</summary>
    private void Trim()
    {
        var ended = runs.Values.Where(entry => entry.Result is not null).OrderBy(entry => entry.EndedAt).ToList();
        foreach (var entry in ended.Take(Math.Max(0, ended.Count - KeptEndedRuns)))
        {
            runs.Remove(entry.RunId);
        }
    }

    /// <summary>
    /// Ends what is left without waiting: the host may dispose the services before or without <see cref="StopAsync"/>
    /// (tests), so neither may rely on the other. The token sources are only cancelled, not disposed, because a run
    /// that still ends reads its token.
    /// </summary>
    public void Dispose()
    {
        List<Entry> active;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            stopping = true;
            active = [.. runs.Values.Where(entry => entry.Result is null)];
        }

        foreach (var entry in active)
        {
            entry.Cancellation.Cancel();
        }

        lifetime.Cancel();
    }

    private sealed class Entry(PreparedRun prepared, DateTimeOffset startedAt)
    {
        public RunId RunId { get; } = prepared.RunId;

        public BriefingRequest Request { get; } = prepared.Request;

        public IReadOnlyList<ServerOutage> Outages { get; } = prepared.Outages;

        public string? TraceId { get; } = prepared.TraceId;

        public ActivityContext? Context { get; } = prepared.Context;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public CancellationTokenSource Cancellation { get; } = new();

        public Dictionary<RunStep, StepView> Steps { get; } = [];

        public List<Action<RunView>> Subscribers { get; } = [];

        public BudgetUsage Usage { get; set; } = NoUsage;

        public RunResult? Result { get; set; }

        public DateTimeOffset? EndedAt { get; set; }

        public bool ShuttingDown { get; set; }

        public Task? Work { get; set; }

        public RunView View() => new(RunId, Request.Subject, Request.Appointment, StartedAt, new Dictionary<RunStep, StepView>(Steps), Usage, Outages, TraceId, Result, EndedAt);
    }

    private sealed class Subscription(Action dispose) : IDisposable
    {
        public static readonly IDisposable None = new Subscription(() => { });

        public void Dispose() => dispose();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Lauf {RunId} gestartet")]
    private static partial void LogStarted(ILogger logger, string runId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Lauf {RunId} beendet: {Status}")]
    private static partial void LogEnded(ILogger logger, string runId, RunStatus status);

    [LoggerMessage(Level = LogLevel.Information, Message = "Lauf {RunId}: Abbruch angefordert")]
    private static partial void LogCancelRequested(ILogger logger, string runId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kein Lauf gestartet: kein MCP-Server erreichbar")]
    private static partial void LogNoServer(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Lauf {RunId}: unerwarteter Fehler ({Type})")]
    private static partial void LogUnexpected(ILogger logger, string runId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lauf {RunId}: Beobachter fehlgeschlagen ({Type})")]
    private static partial void LogSubscriberFailed(ILogger logger, string runId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Herunterfahren: {Count} Läufe haben ihren Status nicht rechtzeitig gespeichert")]
    private static partial void LogShutdownTimeout(ILogger logger, int count);
}
