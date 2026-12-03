using System.Diagnostics;

using Microsoft.Agents.AI.Workflows;

using Weibel.Spike.Workflows;

namespace Weibel.Workflow.Tests;

// The namespace Weibel.Workflow would hide the framework's Workflow type.
using Workflow = Microsoft.Agents.AI.Workflows.Workflow;

/// <summary>Learning tests (task 1.1): fan-out, checkpoints across processes, approval and rejection.</summary>
public class SpikeWorkflowTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fan_out_branches_run_in_parallel()
    {
        var delay = TimeSpan.FromSeconds(1);
        var stopwatch = Stopwatch.StartNew();

        await using var run = await InProcessExecution.RunStreamingAsync(FanOutWorkflow.Build(delay), "Thema", cancellationToken: Token);
        var outputs = new List<object?>();
        await foreach (var evt in run.WatchStreamAsync(Token))
        {
            if (evt is WorkflowOutputEvent output)
            {
                outputs.Add(output.Data);
            }
        }

        stopwatch.Stop();
        Assert.Equal(["research:Thema + travel:Thema"], outputs);
        Assert.True(stopwatch.Elapsed < delay * 1.8, $"took {stopwatch.Elapsed}, expected parallel branches");
    }

    /// <summary>
    /// One "process": a new workflow, store and manager. Starts the run, or resumes it from the latest checkpoint and
    /// answers the pending approval request (re-emitted on resume); runs until the workflow waits again or ends.
    /// </summary>
    private static async Task<(Draft? Pending, string? Output)> StepAsync(DirectoryInfo directory, string runId, Decision? decision)
    {
        var (manager, store) = ApprovalWorkflow.FileCheckpoints(directory);
        using var _ = store;
        var workflow = ApprovalWorkflow.Build();

        await using var run = decision is null
            ? await InProcessExecution.RunStreamingAsync(workflow, "Bahninfrastruktur", manager, runId, Token)
            : await InProcessExecution.ResumeStreamingAsync(workflow, (await manager.GetLatestCheckpointAsync(runId, Token))!, manager, Token);

        Draft? pending = null;
        string? output = null;
        var watching = true;
        while (watching)
        {
            ExternalRequest? request = null;
            await foreach (var evt in run.WatchStreamAsync(blockOnPendingRequest: false, Token))
            {
                switch (evt)
                {
                    case RequestInfoEvent info:
                        request = info.Request;
                        break;
                    case WorkflowOutputEvent workflowOutput:
                        output = workflowOutput.Data as string;
                        break;
                    case WorkflowErrorEvent error:
                        throw new InvalidOperationException("workflow failed", error.Exception);
                    case ExecutorFailedEvent failed:
                        throw new InvalidOperationException($"{failed.ExecutorId} failed: {failed.Data}");
                }
            }

            // Without blocking, the stream ends at the pending request; after a response it has to be watched again.
            pending = request is not null && request.TryGetDataAs<Draft>(out var draft) ? draft : null;
            watching = request is not null && decision is not null;
            if (watching)
            {
                await run.SendResponseAsync(request!.CreateResponse(decision!));
                decision = null;
            }
        }

        return (pending, output);
    }

    [Fact]
    public async Task Approval_survives_a_new_process_and_rejections_go_back_to_the_author()
    {
        var directory = Directory.CreateTempSubdirectory("weibel-checkpoints-");
        try
        {
            const string runId = "run-1";

            var (first, output) = await StepAsync(directory, runId, decision: null);
            Assert.Equal(new Draft("Bahninfrastruktur", 0, null), first);
            Assert.Null(output);
            Assert.NotEmpty(directory.EnumerateFiles());

            var (second, _) = await StepAsync(directory, runId, new Decision(false, "Quellen fehlen"));
            Assert.Equal(new Draft("Bahninfrastruktur", 1, "Quellen fehlen"), second);

            var (third, final) = await StepAsync(directory, runId, new Decision(true, null));
            Assert.Null(third);
            Assert.Equal("Freigegeben: Bahninfrastruktur (Revision 1)", final);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
