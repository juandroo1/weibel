using System.Diagnostics;
using System.Security.Claims;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Web.Accounts;
using Weibel.Web.Health;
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

    /// <summary>The language model is not ready (spec 003, AK-6.2); <see cref="StartResult.Message"/> says what to do. No run was created.</summary>
    NoModel,

    /// <summary>The person has a briefing in work already (spec 004, AK-5.4); <see cref="StartResult.ActiveRun"/> names it.</summary>
    BusyOwn,
}

/// <summary>What <see cref="RunCoordinator.StartAsync"/> did.</summary>
public sealed record StartResult(
    StartOutcome Outcome,
    RunId? RunId = null,
    IReadOnlyList<IntakeError>? Errors = null,
    RunId? ActiveRun = null,
    IReadOnlyList<ServerOutage>? Outages = null,
    string? Message = null);

public enum DecideOutcome
{
    /// <summary>The run continues in the background with the decision.</summary>
    Started,

    /// <summary>The run does not wait for approval (any more); nothing changed.</summary>
    NotWaiting,

    /// <summary>Another place holds the run, e.g. the CLI asking in its terminal (AK-3.6); <see cref="DecideResult.Message"/>.</summary>
    Locked,

    /// <summary>The allowed number of runs is working (AK-1.5); <see cref="DecideResult.ActiveRun"/> names one.</summary>
    Busy,

    /// <summary>A rejection without a comment (AK-3.3).</summary>
    Invalid,

    /// <summary>
    /// With accounts the owner's key is missing or unreadable, or the briefing has no owner (spec 004, plan.md, section 5):
    /// it keeps waiting; <see cref="DecideResult.Message"/> says what to do.
    /// </summary>
    NoKey,

    /// <summary>The owner has another briefing in work (spec 004, AK-5.4); <see cref="DecideResult.ActiveRun"/> names it.</summary>
    BusyOwn,
}

/// <summary>What <see cref="RunCoordinator.DecideAsync"/> did.</summary>
public sealed record DecideResult(DecideOutcome Outcome, string? Message = null, RunId? ActiveRun = null);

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
    DateTimeOffset? EndedAt,
    bool Resumed = false,
    string? Owner = null)
{
    /// <summary>Still working in this process.</summary>
    public bool IsActive => Result is null;
}

/// <summary>
/// Runs of the web UI in the background (plan.md of spec 002, section 4): starts them through the
/// <see cref="RunLauncher"/>, keeps their progress for the pages, limits how many work at once, cancels them on
/// request and when the web UI shuts down. A run does not belong to a browser session (AK-2.3).
/// </summary>
/// <param name="personal">Key, model and cost limit per person; only with accounts (spec 004), null otherwise.</param>
public sealed partial class RunCoordinator(
    RunLauncher launcher, WebSettings settings, LlmStatus model, TimeProvider clock, ILogger<RunCoordinator> logger, PersonalRuns? personal = null)
    : IHostedService, IDisposable
{
    public const string StartSpan = "weibel.web.start";
    public const string CancelSpan = "weibel.web.cancel";
    public const string ResumeSpan = "weibel.web.resume";
    public const string ShutdownMessage = "Abgebrochen: Web-UI beendet.";
    public const string LockedMessage = "Abgebrochen: Konto gesperrt.";
    public const string NoOwnerMessage = "Dieses Briefing wurde ohne Konto erstellt und lässt sich hier nicht fortsetzen. Im Terminal geht es mit «weibel resume».";
    public const string BusyOwnMessage = "Du hast schon ein Briefing in Arbeit. Ein weiteres kannst du starten, sobald es fertig ist oder auf dich wartet.";

    /// <summary>Ended runs kept in memory for their pages; older ones are read from run.json.</summary>
    public const int KeptEndedRuns = 50;

    private static readonly BudgetUsage NoUsage = new(0, 0, 0, 0, false);

    private readonly Lock gate = new();
    private readonly Dictionary<RunId, Entry> runs = [];
    private readonly CancellationTokenSource lifetime = new();
    private int reserved;
    private readonly HashSet<string> reservedOwners = [];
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
                    if (runs.TryGetValue(runId, out var current))
                    {
                        current.Subscribers.Remove(callback);
                    }
                }
            });
        }
    }

    /// <summary>
    /// Checks the input, takes a place among the active runs, connects the MCP servers and starts the run in the
    /// background with the approval set to «later». Returns as soon as the run has its id.
    /// </summary>
    /// <summary>Starts a briefing without accounts (mode local).</summary>
    public Task<StartResult> StartAsync(BriefingInput input, CancellationToken cancellationToken) => StartAsync(input, null, null, cancellationToken);

    /// <summary>
    /// Starts a briefing. With accounts (spec 004, AK-5.1) it runs with the key, the model and the cost limit of
    /// <paramref name="person"/>: without a key nothing starts (AK-5.2), and a person has at most one briefing in work (AK-5.4).
    /// </summary>
    /// <param name="person">The signed-in person; ignored without accounts.</param>
    /// <param name="chosenModel">The model of the form; null: the model of the account.</param>
    public async Task<StartResult> StartAsync(BriefingInput input, ClaimsPrincipal? person, string? chosenModel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var intake = launcher.Validate(input);
        if (!intake.IsValid)
        {
            return new StartResult(StartOutcome.Invalid, Errors: intake.FieldErrors);
        }

        var runLauncher = launcher;
        string? owner = null;
        if (Accounts)
        {
            // The person's key instead of the server's model (AK-5.1, AK-5.2); never a key from the form.
            var run = person is null ? new PersonalRun(PersonalRunState.NoAccount) : await personal!.ForStartAsync(person, chosenModel);
            if (!run.IsReady)
            {
                LogNoModel(logger, run.State.ToString());
                return new StartResult(StartOutcome.NoModel, Message: run.Message);
            }

            owner = run.Owner!;
            runLauncher = launcher.ForAccount(personal!.Configuration(run), owner, run.Model!);
        }
        else
        {
            // Second safeguard behind the form (spec 003, AK-6.2): a run without a ready model would only end with an error.
            var readiness = await model.GetAsync(cancellationToken);
            if (!readiness.IsReady)
            {
                LogNoModel(logger, readiness.Detail);
                return new StartResult(StartOutcome.NoModel, Message: readiness.Message);
            }
        }

        lock (gate)
        {
            var active = runs.Values.Where(entry => entry.Result is null).OrderBy(entry => entry.StartedAt).ToList();
            if (owner is not null && (active.FirstOrDefault(entry => entry.Owner == owner) is not null || reservedOwners.Contains(owner)))
            {
                return new StartResult(StartOutcome.BusyOwn, ActiveRun: active.FirstOrDefault(entry => entry.Owner == owner)?.RunId, Message: BusyOwnMessage);
            }

            if (stopping || active.Count + reserved >= MaxActiveRuns)
            {
                return new StartResult(StartOutcome.Busy, ActiveRun: active.FirstOrDefault()?.RunId);
            }

            reserved++;
            if (owner is not null)
            {
                reservedOwners.Add(owner);
            }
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
                prepared = await runLauncher.PrepareAsync(intake.Request!, StartSpan, linked.Token);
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

            var entry = new Entry(prepared.RunId, prepared.Request.Subject, prepared.Request.Appointment, clock.GetUtcNow(), NoUsage)
            {
                Outages = prepared.Outages,
                TraceId = prepared.TraceId,
                Context = prepared.Context,
                Owner = owner,
            };
            lock (gate)
            {
                runs[entry.RunId] = entry;
                reserved--;
                if (owner is not null)
                {
                    reservedOwners.Remove(owner);
                }

                released = true;
                Trim();
                entry.Work = Task.Run(
                    () => ExecuteAsync(entry, token => prepared.RunAsync(NoApprovalPrompt.Instance, token, progress => Report(entry, progress)), prepared.DisposeAsync),
                    CancellationToken.None);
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
                    if (owner is not null)
                    {
                        reservedOwners.Remove(owner);
                    }
                }
            }
        }
    }

    /// <summary>
    /// The human's decision on a run that waits for approval (AK-3.3, AK-3.6), from wherever it was started: continues
    /// the run in the background like <c>weibel resume --approve</c> or <c>--reject</c>. After a rejection the run
    /// reports author and fact check again and then waits for the next decision (AK-3.5). Its own trace, with the root
    /// span <c>weibel.web.resume</c>.
    /// </summary>
    public Task<DecideResult> DecideAsync(RunId runId, ApprovalDecision decision, CancellationToken cancellationToken) =>
        DecideAsync(runId, decision, RunScope.Everyone, cancellationToken);

    /// <param name="scope">Only an own briefing with accounts (spec 004, AK-6.2); a foreign one counts as not waiting.</param>
    public async Task<DecideResult> DecideAsync(RunId runId, ApprovalDecision decision, RunScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(decision);
        if (!decision.Approved && string.IsNullOrWhiteSpace(decision.Comment))
        {
            return new DecideResult(DecideOutcome.Invalid, "Für eine Ablehnung braucht es einen Kommentar.");
        }

        var record = await launcher.Store.LoadAsync(runId, cancellationToken);
        if (record is not { Status: RunStatus.AwaitingApproval } || !scope.Allows(record.Owner))
        {
            return new DecideResult(DecideOutcome.NotWaiting, "Der Lauf wartet nicht auf eine Freigabe.");
        }

        if (launcher.Store.IsLocked(runId))
        {
            return new DecideResult(DecideOutcome.Locked, BusyMessage(runId));
        }

        // With accounts the briefing continues with its model and the current key of its owner (AK-4.5, AK-5.1).
        var runLauncher = launcher;
        var owner = record.Owner;
        if (Accounts)
        {
            if (owner is null)
            {
                return new DecideResult(DecideOutcome.NoKey, NoOwnerMessage);
            }

            var run = await personal!.ForResumeAsync(owner, record.Model ?? WeibelModels.Sonnet);
            if (!run.IsReady)
            {
                return new DecideResult(DecideOutcome.NoKey, run.Message);
            }

            runLauncher = launcher.ForAccount(personal.Configuration(run), owner, run.Model!);
        }
        else
        {
            owner = null;
        }

        Entry entry;
        lock (gate)
        {
            var active = runs.Values.Where(other => other.Result is null).OrderBy(other => other.StartedAt).ToList();
            if (active.Any(other => other.RunId == runId))
            {
                return new DecideResult(DecideOutcome.Locked, BusyMessage(runId));
            }

            if (owner is not null && (active.FirstOrDefault(other => other.Owner == owner) is not null || reservedOwners.Contains(owner)))
            {
                return new DecideResult(DecideOutcome.BusyOwn, BusyOwnMessage, active.FirstOrDefault(other => other.Owner == owner)?.RunId);
            }

            if (stopping || active.Count + reserved >= MaxActiveRuns)
            {
                return new DecideResult(DecideOutcome.Busy, ActiveRun: active.FirstOrDefault()?.RunId);
            }

            // The continued run is its own trace (as weibel resume), not a child of the click that decided.
            var previous = Activity.Current;
            Activity.Current = null;
            var span = WeibelTelemetry.Source.StartActivity(ResumeSpan);
            span?.SetTag("weibel.run_id", runId.Value);
            span?.SetTag("weibel.surface", "web");
            span?.SetTag("weibel.approval.approved", decision.Approved);
            span?.SetTag("weibel.model", runLauncher.Model);
            entry = new Entry(runId, record.Subject, record.Appointment, clock.GetUtcNow(), record.Usage)
            {
                TraceId = span?.TraceId.ToString(),
                Context = span?.Context,
                Resumed = true,
                Owner = owner,
            };
            if (runs.TryGetValue(runId, out var earlier))
            {
                // Pages that show the waiting run follow the continued one.
                entry.Subscribers.AddRange(earlier.Subscribers);
            }

            runs[runId] = entry;
            Trim();
            entry.Work = Task.Run(
                () => ExecuteAsync(
                    entry,
                    token => runLauncher.ResumeAsync(runId, new GivenApproval(decision), "weibel.resume", token, progress => Report(entry, progress)),
                    () =>
                    {
                        span?.Dispose();
                        return ValueTask.CompletedTask;
                    }),
                CancellationToken.None);
            Activity.Current = previous;
        }

        LogDecided(logger, runId.Value, decision.Approved);
        ActiveRunsChanged?.Invoke();
        Notify(entry);
        return new DecideResult(DecideOutcome.Started);
    }

    private static string BusyMessage(RunId runId) => $"Lauf {runId} wird gerade an anderer Stelle ausgeführt.";

    private bool Accounts => settings.Auth == WebAuthMode.Accounts && personal is not null;

    /// <summary>
    /// Cancels the briefings in work of an account, e.g. when an administrator locks it (spec 004, AK-2.3); they end
    /// with <see cref="LockedMessage"/>. The number of cancelled briefings.
    /// </summary>
    public int CancelOwnedBy(string owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        List<Entry> owned;
        lock (gate)
        {
            owned = [.. runs.Values.Where(entry => entry.Result is null && entry.Owner == owner)];
            foreach (var entry in owned)
            {
                entry.CancelMessage ??= LockedMessage;
            }
        }

        return owned.Count(entry => Cancel(entry.RunId));
    }

    /// <summary>
    /// Deletes the briefings of a deleted account (spec 004, AK-2.5): cancels those in work and waits for their end,
    /// then removes every folder with this owner and forgets their views. A folder held by another process (e.g.
    /// <c>weibel resume</c> in a terminal) stays; the number of those comes back.
    /// </summary>
    public async Task<int> DeleteOwnedAsync(string owner, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        List<Task> working;
        lock (gate)
        {
            working = [.. runs.Values.Where(entry => entry.Result is null && entry.Owner == owner && entry.Work is not null).Select(entry => entry.Work!)];
            foreach (var entry in runs.Values.Where(entry => entry.Result is null && entry.Owner == owner))
            {
                entry.CancelMessage ??= LockedMessage;
                entry.Cancellation.Cancel();
            }
        }

        try
        {
            await Task.WhenAll(working).WaitAsync(DeleteWait, cancellationToken);
        }
        catch (TimeoutException)
        {
            // A briefing that does not end in time keeps its folder (its lock); it is counted below.
        }

        var kept = 0;
        foreach (var record in await launcher.Store.ListAsync(cancellationToken))
        {
            if (record.Owner != owner || !RunId.TryParse(record.RunId, out var runId))
            {
                continue;
            }

            if (launcher.Store.IsLocked(runId) || !TryDelete(launcher.Store.RunDirectory(runId)))
            {
                kept++;
                continue;
            }

            lock (gate)
            {
                runs.Remove(runId);
            }
        }

        ActiveRunsChanged?.Invoke();
        return kept;
    }

    /// <summary>How long deleting an account waits for its briefings in work to end.</summary>
    public static readonly TimeSpan DeleteWait = TimeSpan.FromSeconds(30);

    private bool TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogUnexpected(logger, Path.GetFileName(directory), exception.GetType().Name);
            return false;
        }
    }

    /// <summary>Cancels a run of this process (AK-2.4): a span in its trace, then its token. False if not active here.</summary>
    public bool Cancel(RunId runId) => Cancel(runId, RunScope.Everyone);

    /// <param name="scope">Only an own briefing with accounts (spec 004, AK-6.2); a foreign one counts as unknown.</param>
    public bool Cancel(RunId runId, RunScope scope)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(scope);
        Entry? entry;
        lock (gate)
        {
            if (!runs.TryGetValue(runId, out entry) || entry.Result is not null || !scope.Allows(entry.Owner))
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
                entry.CancelMessage = ShutdownMessage;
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

    /// <summary>Runs <paramref name="work"/> with the entry's token, then <paramref name="end"/>, and records the result.</summary>
    private async Task ExecuteAsync(Entry entry, Func<CancellationToken, Task<RunResult>> work, Func<ValueTask> end)
    {
        RunResult result;
        try
        {
            result = await work(entry.Cancellation.Token);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The runner saves errors itself; this only happens if it could not, e.g. a locked run directory.
            LogUnexpected(logger, entry.RunId.Value, exception.GetType().Name);
            result = new RunResult(entry.RunId, RunStatus.Failed, exception.Message);
        }
        finally
        {
            await end();
        }

        if (entry.CancelMessage is { } reason && result.Status == RunStatus.Cancelled)
        {
            result = result with { Message = reason };
            try
            {
                if (await launcher.Store.LoadAsync(entry.RunId, CancellationToken.None) is { } record)
                {
                    await launcher.Store.SaveAsync(record with { Message = reason, UpdatedAt = clock.GetUtcNow() }, CancellationToken.None);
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

    private sealed class Entry(RunId runId, string subject, DateTimeOffset appointment, DateTimeOffset startedAt, BudgetUsage usage)
    {
        public RunId RunId { get; } = runId;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public IReadOnlyList<ServerOutage> Outages { get; init; } = [];

        public string? TraceId { get; init; }

        public ActivityContext? Context { get; init; }

        /// <summary>Continued after a decision: research and travel belong to the earlier part.</summary>
        public bool Resumed { get; init; }

        public CancellationTokenSource Cancellation { get; } = new();

        public Dictionary<RunStep, StepView> Steps { get; } = [];

        public List<Action<RunView>> Subscribers { get; } = [];

        public BudgetUsage Usage { get; set; } = usage;

        public RunResult? Result { get; set; }

        public DateTimeOffset? EndedAt { get; set; }

        /// <summary>Why the run is cancelled, when not by its page: shutdown of the web UI, a locked account.</summary>
        public string? CancelMessage { get; set; }

        /// <summary>The account of the run with accounts (spec 004); null otherwise.</summary>
        public string? Owner { get; init; }

        public Task? Work { get; set; }

        public RunView View() =>
            new(RunId, subject, appointment, StartedAt, new Dictionary<RunStep, StepView>(Steps), Usage, Outages, TraceId, Result, EndedAt, Resumed, Owner);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Lauf {RunId}: entschieden, freigegeben {Approved}")]
    private static partial void LogDecided(ILogger logger, string runId, bool approved);

    [LoggerMessage(Level = LogLevel.Information, Message = "Lauf {RunId}: Abbruch angefordert")]
    private static partial void LogCancelRequested(ILogger logger, string runId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kein Lauf gestartet: kein MCP-Server erreichbar")]
    private static partial void LogNoServer(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Kein Lauf gestartet: Sprachmodell nicht bereit ({Detail})")]
    private static partial void LogNoModel(ILogger logger, string detail);

    [LoggerMessage(Level = LogLevel.Error, Message = "Lauf {RunId}: unerwarteter Fehler ({Type})")]
    private static partial void LogUnexpected(ILogger logger, string runId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lauf {RunId}: Beobachter fehlgeschlagen ({Type})")]
    private static partial void LogSubscriberFailed(ILogger logger, string runId, string type);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Herunterfahren: {Count} Läufe haben ihren Status nicht rechtzeitig gespeichert")]
    private static partial void LogShutdownTimeout(ILogger logger, int count);
}
