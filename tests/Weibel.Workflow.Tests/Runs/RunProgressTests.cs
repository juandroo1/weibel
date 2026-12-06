using System.Collections.Concurrent;
using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>Progress messages of a run for a surface (spec 002, AK-2.1, AK-2.2, AK-3.5), against the mocks without cost.</summary>
public class RunProgressTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RunLauncher Launcher(RunFixture fixture, AgentBackends? backends = null, params (string, string?)[] variables) =>
        new(fixture.Configuration(variables), new FixedTimeProvider(RunFixture.Now), backends ?? RunFixture.Backends(), fixture.Http);

    private static async Task<(RunResult Result, List<RunProgress> Progress)> RunAsync(RunLauncher launcher, IApprovalPrompt prompt)
    {
        var progress = new ConcurrentQueue<RunProgress>();
        await using var prepared = await launcher.PrepareAsync(RunFixture.Request, "test.brief", Token);
        var result = await prepared.RunAsync(prompt, Token, progress.Enqueue);
        return (result, [.. progress]);
    }

    private static List<(RunStep, StepState, int, int)> Steps(IEnumerable<RunProgress> progress) =>
        [.. progress.Where(item => item.Step != RunStep.LlmCall).Select(item => (item.Step, item.State, item.Version, item.Round))];

    private static ChatResponse Review(params object[] issues) => FakeChatClient.Text(JsonSerializer.Serialize(new { issues }));

    [Fact]
    public async Task A_run_reports_its_steps_in_order()
    {
        await using var fixture = new RunFixture();

        var (result, progress) = await RunAsync(Launcher(fixture), new ScriptedPrompt(ApprovalChoice.Approve));

        Assert.Equal(RunStatus.Approved, result.Status);
        var steps = Steps(progress);
        var branches = steps.Take(4).ToList();
        Assert.Equal(
            [(RunStep.Research, StepState.Started, 0, 0), (RunStep.Research, StepState.Completed, 0, 0), (RunStep.Travel, StepState.Started, 0, 0), (RunStep.Travel, StepState.Completed, 0, 0)],
            branches.Order());
        Assert.True(branches.IndexOf((RunStep.Research, StepState.Started, 0, 0)) < branches.IndexOf((RunStep.Research, StepState.Completed, 0, 0)));
        Assert.Equal(
            [
                (RunStep.FactCheck, StepState.Started, 0, 0),
                (RunStep.Author, StepState.Started, 0, 0),
                (RunStep.Author, StepState.Completed, 0, 0),
                (RunStep.Reviewer, StepState.Started, 0, 0),
                (RunStep.Reviewer, StepState.Completed, 0, 0),
                (RunStep.Cleanup, StepState.Started, 0, 0),
                (RunStep.Cleanup, StepState.Completed, 0, 0),
                (RunStep.FactCheck, StepState.Completed, 0, 0),
                (RunStep.Approval, StepState.Started, 0, 0),
                (RunStep.Approval, StepState.Completed, 0, 0),
                (RunStep.Output, StepState.Started, 0, 0),
                (RunStep.Output, StepState.Completed, 0, 0),
            ],
            steps.Skip(4));
    }

    [Fact]
    public async Task Revision_rounds_and_versions_after_a_rejection_are_numbered()
    {
        await using var fixture = new RunFixture();
        var issue = new { sentence = "S1", problem = "Die Quelle nennt das Datum nicht.", severity = "major" };
        var reviewer = new FakeChatClient(Review(issue), Review());
        var launcher = Launcher(fixture, RunFixture.Backends(reviewer: reviewer));

        var (result, progress) = await RunAsync(launcher, new ScriptedPrompt(ApprovalChoice.Reject("Bitte kürzer."), ApprovalChoice.Approve));

        Assert.Equal(RunStatus.Approved, result.Status);
        var authors = Steps(progress).Where(step => step.Item1 == RunStep.Author && step.Item2 == StepState.Started).Select(step => (step.Item3, step.Item4));
        Assert.Equal([(0, 0), (0, 1), (1, 0)], authors);
        var approvals = Steps(progress).Where(step => step.Item1 == RunStep.Approval).Select(step => (step.Item2, step.Item3));
        Assert.Equal([(StepState.Started, 0), (StepState.Completed, 0), (StepState.Started, 1), (StepState.Completed, 1)], approvals);
    }

    [Fact]
    public async Task Every_llm_call_reports_the_usage_so_far()
    {
        await using var fixture = new RunFixture();

        var (result, progress) = await RunAsync(Launcher(fixture), NoApprovalPrompt.Instance);

        var calls = progress.Where(item => item.Step == RunStep.LlmCall).ToList();
        var record = await fixture.Store.LoadAsync(result.RunId, Token);
        Assert.Equal(record!.Usage.LlmCalls, calls.Count);
        // Research and travel run in parallel, so two messages can arrive in either order; the largest is the total.
        Assert.Equal(record.Usage.InputTokens, calls.Max(call => call.Usage.InputTokens));
        Assert.Equal(record.Usage.CostUsd, calls.Max(call => call.Usage.CostUsd));
        Assert.All(progress, item => Assert.Equal(RunFixture.Now, item.At));
    }

    [Fact]
    public async Task Without_perron_travel_is_skipped()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture, null, ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        var (_, progress) = await RunAsync(launcher, NoApprovalPrompt.Instance);

        Assert.Contains((RunStep.Travel, StepState.Skipped, 0, 0), Steps(progress));
        Assert.DoesNotContain((RunStep.Travel, StepState.Started, 0, 0), Steps(progress));
    }

    [Fact]
    public async Task Without_parlament_research_and_fact_check_are_skipped()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture, null, ("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()));

        var (_, progress) = await RunAsync(launcher, NoApprovalPrompt.Instance);

        var steps = Steps(progress);
        Assert.Contains((RunStep.Research, StepState.Skipped, 0, 0), steps);
        Assert.Contains((RunStep.FactCheck, StepState.Skipped, 0, 0), steps);
        Assert.DoesNotContain(steps, step => step.Item1 == RunStep.Author);
    }

    [Fact]
    public async Task An_observer_that_throws_does_not_stop_the_run()
    {
        await using var fixture = new RunFixture();
        var launcher = Launcher(fixture);
        await using var prepared = await launcher.PrepareAsync(RunFixture.Request, "test.brief", Token);

        var result = await prepared.RunAsync(NoApprovalPrompt.Instance, Token, _ => throw new InvalidOperationException("Anzeige kaputt"));

        Assert.Equal(RunStatus.AwaitingApproval, result.Status);
    }

    [Fact]
    public async Task Resume_reports_the_progress_of_the_next_version()
    {
        await using var fixture = new RunFixture();
        var (waiting, _) = await RunAsync(Launcher(fixture), NoApprovalPrompt.Instance);
        var progress = new ConcurrentQueue<RunProgress>();

        var result = await Launcher(fixture).ResumeAsync(
            waiting.RunId, new GivenApproval(ApprovalDecision.Reject("Bitte kürzer.")), "test.resume", Token, progress.Enqueue);

        Assert.Equal(RunStatus.AwaitingApproval, result.Status);
        var steps = Steps(progress);
        Assert.Equal((RunStep.Approval, StepState.Completed, 0, 0), steps[0]);
        Assert.Contains((RunStep.Author, StepState.Started, 1, 0), steps);
        Assert.Equal((RunStep.Approval, StepState.Started, 1, 0), steps[^1]);
    }
}
