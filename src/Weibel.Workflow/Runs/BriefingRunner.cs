using Microsoft.Agents.AI.Workflows;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Workflow.Output;

namespace Weibel.Workflow.Runs;

/// <summary>How a start or a resume ended for the CLI: status, message and the exit code of plan.md, section 5.</summary>
/// <param name="Outputs">The files written after the approval (AK-7.1); empty otherwise.</param>
public sealed record RunResult(RunId RunId, RunStatus Status, string? Message, IReadOnlyList<string>? Outputs = null)
{
    public int ExitCode => Status switch
    {
        RunStatus.Approved or RunStatus.Rejected => 0,
        RunStatus.AwaitingApproval => 2,
        RunStatus.BudgetExceeded => 3,
        _ => 1,
    };
}

/// <summary>
/// Hosts a run of <see cref="BriefingWorkflow"/>: starts it or continues it from its last checkpoint, asks for the
/// approval at each request and keeps <c>run.json</c> up to date (AK-1.3, AK-6.1 to AK-6.4, AK-8.2).
/// </summary>
public sealed class BriefingRunner(RunStore store, TimeProvider clock)
{
    /// <summary>Starts a run for a checked request.</summary>
    public async Task<RunResult> StartAsync(RunId runId, BriefingRequest request, RunServices services, IApprovalPrompt prompt, string? traceId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(services);
        var active = clock.GetTimestamp();
        var now = clock.GetUtcNow();
        var record = new RunRecord(
            runId.Value, RunStatus.Running, request.Subject, request.Appointment, request.Language.ToString().ToLowerInvariant(), now, now,
            services.Budget.Usage, 0, traceId is null ? [] : [traceId], null, Variant: services.Variant);
        await store.SaveAsync(record, CancellationToken.None);

        var (manager, checkpoints) = store.Checkpoints(runId);
        using var _ = checkpoints;
        StreamingRun run;
        try
        {
            run = await InProcessExecution.RunStreamingAsync(BriefingWorkflow.Build(services, record.Variant), request, manager, runId.Value, cancellationToken);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return await EndAsync(record, services, Failure(exception), active);
        }

        await using (run)
        {
            return await WatchAsync(run, record, services, prompt, active, cancellationToken);
        }
    }

    /// <summary>
    /// Continues a run that waits for approval, in this or a new process (AK-6.3). Research and travel are done, so
    /// the services need no MCP tools. A run in any other status is not continued.
    /// </summary>
    public async Task<RunResult> ResumeAsync(RunId runId, RunServices services, IApprovalPrompt prompt, string? traceId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(services);
        var active = clock.GetTimestamp();
        var record = await store.LoadAsync(runId, cancellationToken);
        if (record is null)
        {
            return new RunResult(runId, RunStatus.Failed, $"Lauf {runId} nicht gefunden.");
        }

        if (record.Status != RunStatus.AwaitingApproval)
        {
            var reason = record.Status == RunStatus.BudgetExceeded
                ? "wurde wegen des Budgets abgebrochen; ein Fortsetzen ist nicht vorgesehen"
                : $"wartet nicht auf Freigabe (Status: {RunStatusText.German(record.Status)})";
            return new RunResult(runId, RunStatus.Failed, $"Lauf {runId} {reason}.");
        }

        var (manager, checkpoints) = store.Checkpoints(runId);
        using var _ = checkpoints;
        var checkpoint = await manager.GetLatestCheckpointAsync(runId.Value, cancellationToken);
        if (checkpoint is null)
        {
            return new RunResult(runId, RunStatus.Failed, $"Kein Checkpoint für Lauf {runId}.");
        }

        record = record with { Status = RunStatus.Running, TraceIds = traceId is null ? record.TraceIds : [.. record.TraceIds, traceId] };
        StreamingRun run;
        try
        {
            run = await InProcessExecution.ResumeStreamingAsync(BriefingWorkflow.Build(services, record.Variant), checkpoint, manager, cancellationToken);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return await EndAsync(record, services, Failure(exception), active);
        }

        await using (run)
        {
            return await WatchAsync(run, record, services, prompt, active, cancellationToken);
        }
    }

    /// <summary>Follows the run to its output, an error or an approval request; at each request the prompt decides.</summary>
    /// <param name="active">Start of the current stretch of machine time; the wait at the prompt does not count.</param>
    private async Task<RunResult> WatchAsync(StreamingRun run, RunRecord record, RunServices services, IApprovalPrompt prompt, long active, CancellationToken cancellationToken)
    {
        while (true)
        {
            ExternalRequest? pending = null;
            RunOutcome? outcome = null;
            Exception? failure = null;
            try
            {
                await foreach (var evt in run.WatchStreamAsync(blockOnPendingRequest: false, cancellationToken))
                {
                    switch (evt)
                    {
                        case RequestInfoEvent info:
                            pending = info.Request;
                            break;
                        case WorkflowOutputEvent { Data: RunOutcome result }:
                            outcome = result;
                            break;
                        case ExecutorFailedEvent failed:
                            failure ??= failed.Data;
                            break;
                        case WorkflowErrorEvent error:
                            failure ??= error.Exception;
                            break;
                    }
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                failure ??= exception;
            }

            if (failure is not null || (cancellationToken.IsCancellationRequested && outcome is null && pending is null))
            {
                return await EndAsync(record, services, Failure(failure ?? new OperationCanceledException(cancellationToken)), active);
            }

            if (outcome is not null)
            {
                return await FinishAsync(record with { Rejections = outcome.Rejections }, services, outcome, active);
            }

            if (pending is null || !pending.TryGetDataAs<ApprovalRequest>(out var request))
            {
                return await EndAsync(record, services, (RunStatus.Failed, "Der Workflow endete ohne Ergebnis und ohne Freigabeanfrage."), active);
            }

            record = record with
            {
                Status = RunStatus.AwaitingApproval,
                Rejections = request.Rejections,
                Usage = services.Budget.Usage,
                UpdatedAt = clock.GetUtcNow(),
                ActiveSeconds = record.ActiveSeconds + clock.GetElapsedTime(active).TotalSeconds,
            };
            await store.SaveAsync(record, CancellationToken.None);

            var choice = await prompt.AskAsync(record.RunId, request, cancellationToken);
            if (choice.Decision is null)
            {
                return new RunResult(Id(record), RunStatus.AwaitingApproval, null);
            }

            record = record with { Status = RunStatus.Running, UpdatedAt = clock.GetUtcNow() };
            await store.SaveAsync(record, CancellationToken.None);
            active = clock.GetTimestamp();
            await run.SendResponseAsync(pending.CreateResponse(choice.Decision));
        }
    }

    /// <summary>
    /// The workflow's output: after the approval the files are written (AK-7.1), after the last rejection nothing
    /// (AK-7.2). A failure while writing ends the run with an error.
    /// </summary>
    /// <summary>Message of a run without research that was rejected: the author has nothing to revise (AK-8.3).</summary>
    public const string WithoutResearchRejected = "Ohne Recherche gibt es nichts zu überarbeiten.";

    private async Task<RunResult> FinishAsync(RunRecord record, RunServices services, RunOutcome outcome, long active)
    {
        if (outcome.Status != RunStatus.Approved)
        {
            var message = outcome.Status == RunStatus.Rejected && outcome.State.WithoutResearch ? WithoutResearchRejected : null;
            return await EndAsync(record, services, (outcome.Status, message), active);
        }

        var final = Final(record, services, (RunStatus.Approved, null), active);
        try
        {
            var outputs = await RunOutput.WriteAsync(store.RunDirectory(Id(record)), final, outcome, services.Configuration, CancellationToken.None);
            await store.SaveAsync(final, CancellationToken.None);
            return new RunResult(Id(record), RunStatus.Approved, null, outputs);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return await EndAsync(record, services, (RunStatus.Failed, $"Ausgabe nicht geschrieben: {exception.Message}"), active);
        }
    }

    private async Task<RunResult> EndAsync(RunRecord record, RunServices services, (RunStatus Status, string? Message) end, long active)
    {
        await store.SaveAsync(Final(record, services, end, active), CancellationToken.None);
        return new RunResult(Id(record), end.Status, end.Message);
    }

    private RunRecord Final(RunRecord record, RunServices services, (RunStatus Status, string? Message) end, long active) => record with
    {
        Status = end.Status,
        Message = end.Message,
        Usage = services.Budget.Usage,
        UpdatedAt = clock.GetUtcNow(),
        ActiveSeconds = record.ActiveSeconds + clock.GetElapsedTime(active).TotalSeconds,
    };

    private static RunId Id(RunRecord record) => RunId.TryParse(record.RunId, out var id) ? id : throw new InvalidOperationException(record.RunId);

    /// <summary>The budget ends a run with its own status (AK-8.2); anything else is an error.</summary>
    private static (RunStatus, string) Failure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is BudgetExceededException budget)
            {
                return (RunStatus.BudgetExceeded, budget.Message);
            }

            if (current is AggregateException aggregate && aggregate.InnerExceptions.Select(inner => Failure(inner)).FirstOrDefault(found => found.Item1 == RunStatus.BudgetExceeded) is { Item2: not null } found)
            {
                return found;
            }
        }

        return exception is OperationCanceledException ? (RunStatus.Failed, "Abgebrochen.") : (RunStatus.Failed, exception.Message);
    }
}

/// <summary>Status texts of <c>weibel runs</c> (plan.md, section 5).</summary>
public static class RunStatusText
{
    public static string German(RunStatus status) => status switch
    {
        RunStatus.Running => "läuft",
        RunStatus.AwaitingApproval => "wartet auf Freigabe",
        RunStatus.Approved => "freigegeben",
        RunStatus.Rejected => "abgelehnt",
        RunStatus.BudgetExceeded => "abgebrochen (Budget)",
        _ => "Fehler",
    };
}
