using System.Diagnostics;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Workflow.Intake;

namespace Weibel.Workflow.Runs;

/// <summary>A MCP server that could not be connected at the start of a run, and why (AK-8.3).</summary>
public sealed record ServerOutage(McpServerDefinition Server, string Reason)
{
    /// <summary>What a run does without both servers (AK-8.3), as the CLI and the web UI say it.</summary>
    public const string NoBriefing = "Ohne beide Server ist kein Briefing möglich.";

    /// <summary>What a run does without this one server (AK-8.3), as the CLI and the web UI say it.</summary>
    public static string ConsequenceOf(McpServerDefinition server, McpSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return server == settings.Parlament ? "Der Lauf geht ohne Recherche weiter (nur Anreise)." : "Der Lauf geht ohne Anreise weiter.";
    }
}

/// <summary>
/// Puts a run together for every surface (CLI, web UI): intake, run id, MCP connections with the rules of AK-8.3,
/// services, budget and the root span. What a surface says to the human stays in the surface.
/// </summary>
/// <param name="mcpHttp">HTTP client per MCP server; null or a null result uses the default (tests pass the mocks).</param>
/// <param name="backends">LLM backends per role; null uses the configured backend (tests pass fake models).</param>
/// <param name="surface">Where this process works on runs: origin of new runs and of decisions (spec 002, AK-6.2).</param>
public sealed class RunLauncher(
    WeibelConfiguration configuration,
    TimeProvider clock,
    AgentBackends? backends = null,
    Func<McpServerDefinition, HttpClient?>? mcpHttp = null,
    RunSurface surface = RunSurface.Cli)
{
    public WeibelConfiguration Configuration { get; } = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public RunStore Store { get; } = new(configuration.Data.DataDirectory);

    /// <summary>Account the runs of this launcher belong to (spec 004); null for the CLI, evals and the web UI without accounts.</summary>
    public string? Owner { get; private init; }

    /// <summary>Model of every role chosen by the person (spec 004, AK-4.4); null when the configuration decides.</summary>
    public string? Model { get; private init; }

    /// <summary>
    /// The same launcher for the run of one person (spec 004, plan.md, section 5): their configuration (backend api with
    /// their key, their model for every role, their cost limit), with the clock, the MCP clients and, in tests, the
    /// fake models of this launcher.
    /// </summary>
    public RunLauncher ForAccount(WeibelConfiguration personal, string owner, string model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        return new RunLauncher(personal, clock, backends, mcpHttp, surface) { Owner = owner, Model = model };
    }

    /// <summary>The surface as written in run.json, run-report.json and the spans: <c>cli</c>, <c>web</c> or <c>eval</c>.</summary>
    public string Surface => surface.ToString().ToLowerInvariant();

    /// <summary>Checks a request with the clock of the launcher (AK-1.2), before any connection or LLM call.</summary>
    public IntakeResult Validate(BriefingInput input) => new Intake.Intake(clock, Configuration.Workflow).Validate(input);

    /// <summary>
    /// Gives the run its id, starts the root span and connects both MCP servers. The run itself starts with
    /// <see cref="PreparedRun.RunAsync"/>, so that the surface can report the id and the outages first.
    /// </summary>
    /// <param name="activityName">Name of the root span, e.g. <c>weibel.brief</c>.</param>
    public async Task<PreparedRun> PrepareAsync(BriefingRequest request, string activityName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var runId = RunId.New(clock);
        var previous = Activity.Current;
        var activity = WeibelTelemetry.Source.StartActivity(activityName);
        activity?.SetTag("weibel.run_id", runId.Value);
        activity?.SetTag("weibel.surface", Surface);
        activity?.SetTag("weibel.model", Model);
        try
        {
            var settings = Configuration.McpSettings;
            var (parlament, parlamentError) = await TryConnectAsync(settings, settings.Parlament, cancellationToken);
            var (perron, perronError) = await TryConnectAsync(settings, settings.Perron, cancellationToken);
            List<ServerOutage> outages = [];
            if (parlamentError is not null)
            {
                outages.Add(new ServerOutage(settings.Parlament, parlamentError));
            }

            if (perronError is not null)
            {
                outages.Add(new ServerOutage(settings.Perron, perronError));
            }

            return new PreparedRun(this, runId, request, activity, parlament, perron, outages);
        }
        catch
        {
            activity?.Dispose();
            throw;
        }
        finally
        {
            // The span stays open for the run; the caller's flow keeps its own current span.
            Activity.Current = previous;
        }
    }

    /// <summary>Continues a run that waits for approval (AK-6.3); needs no MCP server.</summary>
    /// <param name="activityName">Name of the root span, e.g. <c>weibel.resume</c>.</param>
    /// <param name="onProgress">Progress of the continued run (spec 002, AK-3.5); null for none.</param>
    public async Task<RunResult> ResumeAsync(
        RunId runId, IApprovalPrompt prompt, string activityName, CancellationToken cancellationToken, Action<RunProgress>? onProgress = null)
    {
        ArgumentNullException.ThrowIfNull(runId);
        using var activity = WeibelTelemetry.Source.StartActivity(activityName);
        activity?.SetTag("weibel.run_id", runId.Value);
        activity?.SetTag("weibel.surface", Surface);
        activity?.SetTag("weibel.model", Model);
        var services = Services(null, null, null, null, onProgress);
        var result = await Runner().ResumeAsync(runId, services, prompt, activity?.TraceId.ToString(), cancellationToken);
        SetStatus(activity, result);
        return result;
    }

    internal BriefingRunner Runner() => new(Store, clock);

    internal RunServices Services(McpToolSource? parlament, McpToolSource? perron, string? parlamentError, string? perronError, Action<RunProgress>? onProgress) =>
        new(Configuration, new RunBudget(Configuration.Budget), backends)
        {
            ParlamentTools = parlament?.Select(McpSettings.ParlamentTools),
            PerronTools = perron?.Select(McpSettings.PerronTools),
            ParlamentError = parlamentError,
            PerronError = perronError,
            Clock = clock,
            Surface = surface,
            OnProgress = onProgress,
            Owner = Owner,
            Model = Model,
        };

    internal static void SetStatus(Activity? activity, RunResult result)
    {
        activity?.SetTag("weibel.run.status", result.Status.ToString());
        activity?.SetStatus(
            result.Status is RunStatus.Failed or RunStatus.BudgetExceeded or RunStatus.Cancelled ? ActivityStatusCode.Error : ActivityStatusCode.Ok, result.Message);
    }

    /// <summary>The server's tools, or the reason it could not be connected.</summary>
    private async Task<(McpToolSource? Source, string? Error)> TryConnectAsync(McpSettings settings, McpServerDefinition server, CancellationToken cancellationToken)
    {
        try
        {
            return (await McpToolSource.ConnectAsync(server, settings.Timeout, settings.RecordDirectory, mcpHttp?.Invoke(server), cancellationToken), null);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            var message = exception.Message.TrimEnd();
            return (null, message.EndsWith('.') ? message : message + ".");
        }
    }
}

/// <summary>
/// A run with its id and connections, not yet started. Without both MCP servers it cannot run (AK-8.3); disposing it
/// closes the connections and the root span.
/// </summary>
public sealed class PreparedRun : IAsyncDisposable
{
    private readonly RunLauncher launcher;
    private readonly Activity? activity;
    private readonly McpToolSource? parlament;
    private readonly McpToolSource? perron;
    private bool started;

    internal PreparedRun(
        RunLauncher launcher, RunId runId, BriefingRequest request, Activity? activity, McpToolSource? parlament, McpToolSource? perron, IReadOnlyList<ServerOutage> outages)
    {
        this.launcher = launcher;
        RunId = runId;
        Request = request;
        this.activity = activity;
        this.parlament = parlament;
        this.perron = perron;
        Outages = outages;
    }

    public RunId RunId { get; }

    public BriefingRequest Request { get; }

    /// <summary>Trace of the run (root span), or null without telemetry.</summary>
    public string? TraceId => activity?.TraceId.ToString();

    /// <summary>Context of the root span, so that a surface can add its own spans to the trace of the run (AK-6.1).</summary>
    public ActivityContext? Context => activity?.Context;

    /// <summary>Servers that could not be connected; the run goes on without them as long as one is there.</summary>
    public IReadOnlyList<ServerOutage> Outages { get; }

    /// <summary>At least one MCP server is connected.</summary>
    public bool CanRun => parlament is not null || perron is not null;

    /// <summary>Runs the workflow to its output, an error or the approval, where the prompt decides.</summary>
    /// <param name="onProgress">Progress of the run (spec 002, AK-2.1, AK-2.2); null for none.</param>
    /// <exception cref="InvalidOperationException">Without both servers, or when the run was already started.</exception>
    public async Task<RunResult> RunAsync(IApprovalPrompt prompt, CancellationToken cancellationToken, Action<RunProgress>? onProgress = null)
    {
        if (!CanRun)
        {
            throw new InvalidOperationException("Ohne beide MCP-Server ist kein Lauf möglich.");
        }

        if (started)
        {
            throw new InvalidOperationException($"Lauf {RunId} wurde schon gestartet.");
        }

        started = true;
        var previous = Activity.Current;
        Activity.Current = activity ?? previous;
        try
        {
            var services = launcher.Services(parlament, perron, Error(launcher.Configuration.McpSettings.Parlament), Error(launcher.Configuration.McpSettings.Perron), onProgress);
            var result = await launcher.Runner().StartAsync(RunId, Request, services, prompt, activity?.TraceId.ToString(), cancellationToken);
            RunLauncher.SetStatus(activity, result);
            return result;
        }
        finally
        {
            Activity.Current = previous;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!CanRun)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "Kein MCP-Server erreichbar.");
        }

        if (parlament is not null)
        {
            await parlament.DisposeAsync();
        }

        if (perron is not null)
        {
            await perron.DisposeAsync();
        }

        activity?.Dispose();
    }

    private string? Error(McpServerDefinition server) => Outages.FirstOrDefault(outage => outage.Server == server)?.Reason;
}
