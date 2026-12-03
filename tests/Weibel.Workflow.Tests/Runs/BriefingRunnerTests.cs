using Weibel.Core.Budget;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Tests.Shared;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>The workflow with approval, checkpoints and resume (AK-6.1 to AK-6.4, AK-8.2) against the mocks, without cost.</summary>
[Collection(nameof(ActivityTests))]
public class BriefingRunnerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly TimeProvider Clock = new FixedTimeProvider(RunFixture.Now);

    /// <summary>Starts a run in "this process" with fresh services, as <c>weibel brief</c> does.</summary>
    private static async Task<(RunResult Result, RunServices Services)> StartAsync(
        RunFixture fixture, IApprovalPrompt prompt, AgentBackends? backends = null, params (string, string?)[] variables)
    {
        var configuration = fixture.Configuration(variables);
        var (parlament, perron) = await fixture.ConnectAsync(configuration, Token);
        await using (parlament)
        await using (perron)
        {
            var services = new RunServices(configuration, new RunBudget(configuration.Budget), backends ?? RunFixture.Backends())
            {
                ParlamentTools = parlament.Select(McpSettings.ParlamentTools),
                PerronTools = perron.Select(McpSettings.PerronTools),
            };
            var runId = RunId.New(Clock);
            var result = await new BriefingRunner(fixture.Store, Clock).StartAsync(runId, RunFixture.Request, services, prompt, "trace-1", Token);
            return (result, services);
        }
    }

    /// <summary>Continues a run as in a new process: new services, new budget, no MCP connection.</summary>
    private static async Task<(RunResult Result, RunServices Services)> ResumeAsync(
        RunFixture fixture, RunId runId, IApprovalPrompt prompt, AgentBackends? backends = null, params (string, string?)[] variables)
    {
        var configuration = fixture.Configuration(variables);
        var services = new RunServices(configuration, new RunBudget(configuration.Budget), backends ?? new AgentBackends(Author: RunFixture.Author(), Reviewer: RunFixture.Reviewer()));
        var result = await new BriefingRunner(fixture.Store, Clock).ResumeAsync(runId, services, prompt, "trace-2", Token);
        return (result, services);
    }

    [Fact]
    public async Task A_run_pauses_for_approval_with_briefing_travel_and_note_and_keeps_a_checkpoint()
    {
        await using var fixture = new RunFixture();
        var prompt = new ScriptedPrompt();

        var (result, _) = await StartAsync(fixture, prompt);

        Assert.Equal((RunStatus.AwaitingApproval, 2), (result.Status, result.ExitCode));
        var request = Assert.Single(prompt.Requests);
        Assert.Contains("ein stolzes Eisenbahnland [1].", request.Markdown, StringComparison.Ordinal);
        Assert.Contains("## Anreise", request.Markdown, StringComparison.Ordinal);
        Assert.Contains("**Empfehlung:** ab 08.12.2026 09:16 Muri bei Bern", request.Markdown, StringComparison.Ordinal);
        Assert.Contains("## Prüfvermerk\n\nFaktencheck bestanden", request.Markdown, StringComparison.Ordinal);
        Assert.Equal((true, 0, 3), (request.Passed, request.Rejections, request.MaxRejections));

        var record = await fixture.Store.LoadAsync(result.RunId, Token);
        Assert.NotNull(record);
        Assert.Equal(RunStatus.AwaitingApproval, record.Status);
        Assert.Equal(("Ausbau Bahninfrastruktur", "de", 0), (record.Subject, record.Language, record.Rejections));
        Assert.Equal(RunFixture.Request.Appointment, record.Appointment);
        Assert.Equal(6, record.Usage.LlmCalls);
        Assert.Equal(["trace-1"], record.TraceIds);
        Assert.NotEmpty(fixture.Store.CheckpointDirectory(result.RunId).GetFiles());
    }

    [Fact]
    public async Task Approval_in_a_new_process_ends_the_run_without_new_llm_calls()
    {
        await using var fixture = new RunFixture();
        var (started, _) = await StartAsync(fixture, NoApprovalPrompt.Instance);

        var author = RunFixture.Author();
        var (result, services) = await ResumeAsync(fixture, started.RunId, new GivenApproval(ApprovalDecision.Approve()), new AgentBackends(Author: author));

        Assert.Equal((RunStatus.Approved, 0), (result.Status, result.ExitCode));
        Assert.Empty(author.Requests);
        Assert.Equal(6, services.Budget.Usage.LlmCalls);
        var record = await fixture.Store.LoadAsync(started.RunId, Token);
        Assert.Equal(RunStatus.Approved, record!.Status);
        Assert.Equal(["trace-1", "trace-2"], record.TraceIds);
        Assert.Equal(6, record.Usage.LlmCalls);
    }

    [Fact]
    public async Task Rejection_in_a_new_process_goes_back_to_the_author_with_the_comment_and_waits_again()
    {
        await using var fixture = new RunFixture();
        var (started, _) = await StartAsync(fixture, NoApprovalPrompt.Instance);
        var author = RunFixture.Author(RunFixture.Draft("Roth nannte die Schweiz ein stolzes Eisenbahnland."));
        var reviewer = RunFixture.Reviewer();

        var (result, services) = await ResumeAsync(fixture, started.RunId, new GivenApproval(ApprovalDecision.Reject("Bitte kürzer.")), new AgentBackends(Author: author, Reviewer: reviewer));

        Assert.Equal((RunStatus.AwaitingApproval, 2), (result.Status, result.ExitCode));
        var message = Assert.Single(author.Requests).Messages.Last().Text;
        Assert.Contains("<kommentar-freigabe>\nBitte kürzer.\n</kommentar-freigabe>", message, StringComparison.Ordinal);
        Assert.Contains(RunFixture.Sentence, message, StringComparison.Ordinal);
        Assert.Contains("stolzes Eisenbahnland", message, StringComparison.Ordinal);
        Assert.Single(reviewer.Requests);
        Assert.Equal(8, services.Budget.Usage.LlmCalls);

        var record = await fixture.Store.LoadAsync(started.RunId, Token);
        Assert.Equal((RunStatus.AwaitingApproval, 1, 8), (record!.Status, record.Rejections, record.Usage.LlmCalls));

        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);
        var (approved, _) = await ResumeAsync(fixture, started.RunId, prompt);
        Assert.Equal(RunStatus.Approved, approved.Status);
        Assert.Contains("Roth nannte die Schweiz ein stolzes Eisenbahnland [1].", Assert.Single(prompt.Requests).Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_third_rejection_ends_the_run_as_rejected()
    {
        await using var fixture = new RunFixture();
        var author = RunFixture.Author();
        var prompt = new ScriptedPrompt(ApprovalChoice.Reject("Eins."), ApprovalChoice.Reject("Zwei."), ApprovalChoice.Reject("Drei."));

        var (result, _) = await StartAsync(fixture, prompt, RunFixture.Backends(author));

        Assert.Equal((RunStatus.Rejected, 0), (result.Status, result.ExitCode));
        Assert.Equal(3, author.Requests.Count);
        Assert.Equal([0, 1, 2], prompt.Requests.Select(request => request.Rejections));
        Assert.Contains("Zwei.", author.Requests[2].Messages.Last().Text, StringComparison.Ordinal);
        var record = await fixture.Store.LoadAsync(result.RunId, Token);
        Assert.Equal((RunStatus.Rejected, 3), (record!.Status, record.Rejections));
    }

    [Fact]
    public async Task Max_rejections_comes_from_the_configuration()
    {
        await using var fixture = new RunFixture();
        var prompt = new ScriptedPrompt(ApprovalChoice.Reject("Nein."));

        var (result, _) = await StartAsync(fixture, prompt, null, ("WEIBEL_MAX_REJECTIONS", "1"));

        Assert.Equal(RunStatus.Rejected, result.Status);
        Assert.Equal(1, Assert.Single(prompt.Requests).MaxRejections);
    }

    [Fact]
    public async Task The_budget_ends_the_run_with_exit_code_3_and_no_resume()
    {
        await using var fixture = new RunFixture();

        var (result, _) = await StartAsync(fixture, new ScriptedPrompt(), null, ("WEIBEL_BUDGET_MAX_LLM_CALLS", "5"));

        Assert.Equal((RunStatus.BudgetExceeded, 3), (result.Status, result.ExitCode));
        Assert.StartsWith("Budget erreicht: 5 von höchstens 5 LLM-Aufrufen", result.Message, StringComparison.Ordinal);
        var record = await fixture.Store.LoadAsync(result.RunId, Token);
        Assert.Equal(RunStatus.BudgetExceeded, record!.Status);
        Assert.Equal(result.Message, record.Message);

        var (resumed, _) = await ResumeAsync(fixture, result.RunId, new GivenApproval(ApprovalDecision.Approve()));
        Assert.Equal((RunStatus.Failed, 1), (resumed.Status, resumed.ExitCode));
        Assert.Equal($"Lauf {result.RunId} wurde wegen des Budgets abgebrochen; ein Fortsetzen ist nicht vorgesehen.", resumed.Message);
    }

    [Fact]
    public async Task An_error_of_an_agent_ends_the_run_with_status_error()
    {
        await using var fixture = new RunFixture();
        var author = new FakeChatClient(RunFixture.Draft()) { Failure = new InvalidOperationException("Modell nicht erreichbar.") };

        var (result, _) = await StartAsync(fixture, new ScriptedPrompt(), RunFixture.Backends(author));

        Assert.Equal((RunStatus.Failed, 1), (result.Status, result.ExitCode));
        Assert.Contains("Modell nicht erreichbar.", result.Message, StringComparison.Ordinal);
        Assert.Equal(RunStatus.Failed, (await fixture.Store.LoadAsync(result.RunId, Token))!.Status);
    }

    [Fact]
    public async Task Unknown_or_finished_runs_are_not_continued()
    {
        await using var fixture = new RunFixture();
        RunId.TryParse("20261203-090000-abcd", out var unknown);

        var (missing, _) = await ResumeAsync(fixture, unknown!, new GivenApproval(ApprovalDecision.Approve()));
        Assert.Equal((RunStatus.Failed, "Lauf 20261203-090000-abcd nicht gefunden."), (missing.Status, missing.Message));

        var (approved, _) = await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Approve));
        var (again, _) = await ResumeAsync(fixture, approved.RunId, new GivenApproval(ApprovalDecision.Approve()));
        Assert.Equal($"Lauf {approved.RunId} wartet nicht auf Freigabe (Status: freigegeben).", again.Message);
    }

    [Fact]
    public async Task Runs_are_listed_newest_first()
    {
        await using var fixture = new RunFixture();
        var (first, _) = await StartAsync(fixture, NoApprovalPrompt.Instance);
        var (second, _) = await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Approve));

        var runs = await fixture.Store.ListAsync(Token);

        Assert.Equal(2, runs.Count);
        Assert.Equal([RunStatus.Approved, RunStatus.AwaitingApproval], runs.OrderByDescending(run => run.RunId == second.RunId.Value).Select(run => run.Status));
        Assert.Contains(runs, run => run.RunId == first.RunId.Value);
    }

    [Fact]
    public async Task Workflow_steps_agents_and_fact_check_are_spans_of_one_trace()
    {
        await using var fixture = new RunFixture();
        using var recorder = new ActivityRecorder();

        using (WeibelTelemetry.Source.StartActivity("test.run"))
        {
            await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Approve));
        }

        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "test.run");
        var names = recorder.Completed.Where(activity => activity.TraceId == root.TraceId).Select(activity => activity.DisplayName).ToList();
        Assert.Contains(names, name => name.StartsWith("invoke_workflow", StringComparison.Ordinal));
        foreach (var executor in (string[])["start", "research", "travel", "briefing"])
        {
            Assert.Contains(names, name => name.StartsWith("executor.process", StringComparison.Ordinal) && name.EndsWith(executor, StringComparison.Ordinal));
        }

        foreach (var span in (string[])["invoke_agent research", "invoke_agent travel", "invoke_agent author", "invoke_agent reviewer", "factcheck", "approval.decision"])
        {
            Assert.Contains(names, name => name.StartsWith(span, StringComparison.Ordinal));
        }
    }
}
