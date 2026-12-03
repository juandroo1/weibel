using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Tests.Shared;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>Output after approval only (AK-7.1, AK-7.2) with run-report.json and trace ids (AK-9.2), without cost.</summary>
[Collection(nameof(ActivityTests))]
public class RunOutputTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly string[] Files = [RunOutput.BriefingFile, RunOutput.CalendarFile, RunOutput.ReportFile];

    private static async Task<RunResult> StartAsync(RunFixture fixture, IApprovalPrompt prompt, TimeProvider clock, AgentBackends? backends = null, params (string, string?)[] variables)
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
                Clock = clock,
            };
            return await new BriefingRunner(fixture.Store, clock).StartAsync(RunId.New(clock), RunFixture.Request, services, prompt, "trace-1", Token);
        }
    }

    private static Task<RunResult> ResumeAsync(RunFixture fixture, RunId runId, IApprovalPrompt prompt, TimeProvider clock)
    {
        var configuration = fixture.Configuration();
        var services = new RunServices(configuration, new RunBudget(configuration.Budget), new AgentBackends(Author: RunFixture.Author(), Reviewer: RunFixture.Reviewer())) { Clock = clock };
        return new BriefingRunner(fixture.Store, clock).ResumeAsync(runId, services, prompt, "trace-2", Token);
    }

    private static string[] Written(RunFixture fixture, RunId runId) =>
        [.. Files.Where(file => File.Exists(Path.Combine(fixture.Store.RunDirectory(runId), file)))];

    private static JsonElement Report(RunFixture fixture, RunId runId) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.ReportFile))).RootElement;

    [Fact]
    public async Task Approval_writes_briefing_calendar_and_report()
    {
        await using var fixture = new RunFixture();
        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);

        var result = await StartAsync(fixture, prompt, new TestClock(RunFixture.Now));

        Assert.Equal(RunStatus.Approved, result.Status);
        Assert.Equal(Files, Written(fixture, result.RunId));
        Assert.Equal(Files.Select(file => Path.Combine(fixture.Store.RunDirectory(result.RunId), file)), result.Outputs);
        var directory = fixture.Store.RunDirectory(result.RunId);
        Assert.Equal(Assert.Single(prompt.Requests).Markdown.TrimEnd() + "\n", File.ReadAllText(Path.Combine(directory, RunOutput.BriefingFile)));
        var calendar = File.ReadAllText(Path.Combine(directory, RunOutput.CalendarFile));
        Assert.Contains("SUMMARY:Anreise Bundeshaus ab Muri bei Bern", calendar, StringComparison.Ordinal);
        Assert.Contains("DTEND;TZID=Europe/Zurich:20261208T093900", calendar, StringComparison.Ordinal);
        Assert.Contains("SUMMARY:Termin Bundeshaus: Ausbau Bahninfrastruktur", calendar, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Report_has_usage_steps_checks_and_trace_ids_across_processes()
    {
        await using var fixture = new RunFixture();
        var clock = new TestClock(RunFixture.Now);
        var started = await StartAsync(fixture, new WaitingPrompt(clock, TimeSpan.FromHours(5)), clock, Clocked(clock));

        var result = await ResumeAsync(fixture, started.RunId, new GivenApproval(ApprovalDecision.Approve()), clock);

        Assert.Equal(RunStatus.Approved, result.Status);
        var report = Report(fixture, started.RunId);
        Assert.Equal(started.RunId.Value, report.GetProperty("run_id").GetString());
        Assert.Equal(["trace-1", "trace-2"], report.GetProperty("trace_ids").EnumerateArray().Select(id => id.GetString()));
        Assert.Equal(("approved", "workflow", "claude-code"), (report.GetProperty("status").GetString(), report.GetProperty("variant").GetString(), report.GetProperty("backend").GetString()));

        // Six model calls of 10 s each; the five hours at the prompt are not machine time.
        Assert.Equal(60, report.GetProperty("duration_seconds").GetDouble());
        var usage = report.GetProperty("usage");
        Assert.Equal((6, 600L, 60L), (usage.GetProperty("llm_calls").GetInt32(), usage.GetProperty("input_tokens").GetInt64(), usage.GetProperty("output_tokens").GetInt64()));
        var agents = report.GetProperty("agents").EnumerateArray().ToDictionary(agent => agent.GetProperty("agent").GetString()!, agent => agent.GetProperty("llm_calls").GetInt32());
        Assert.Equal(new Dictionary<string, int> { ["research"] = 2, ["travel"] = 2, ["author"] = 1, ["reviewer"] = 1 }, agents);
        // LLM time is measured with the real stopwatch around each call, not with the test clock.
        Assert.All(report.GetProperty("agents").EnumerateArray(), agent => Assert.True(agent.GetProperty("llm_seconds").GetDouble() >= 0));

        Assert.Equal(["factcheck", "research", "travel"], report.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("name").GetString()!).Order(StringComparer.Ordinal));
        var approval = Assert.Single(report.GetProperty("approvals").EnumerateArray());
        Assert.True(approval.GetProperty("approved").GetBoolean());
        var check = Assert.Single(report.GetProperty("fact_checks").EnumerateArray());
        Assert.Equal((0, 1.0, 1.0), (check.GetProperty("rejection").GetInt32(), check.GetProperty("citation_validity_before_cleanup").GetDouble(), check.GetProperty("citation_validity_after_cleanup").GetDouble()));
        Assert.True(check.GetProperty("note").GetProperty("passed").GetBoolean());
        // One finding; the recorded search returned eight hits, all of them read.
        Assert.Equal((1, 8), (report.GetProperty("research").GetProperty("findings").GetInt32(), report.GetProperty("research").GetProperty("sources_read").GetInt32()));
        Assert.Equal("2026-12-08T09:16:00+01:00", report.GetProperty("travel").GetProperty("recommended").GetProperty("departure").GetString());
        Assert.Equal([RunOutput.BriefingFile, RunOutput.CalendarFile, RunOutput.ReportFile], report.GetProperty("outputs").EnumerateArray().Select(file => file.GetString()));
        Assert.Equal(60, (await fixture.Store.LoadAsync(started.RunId, Token))!.ActiveSeconds);
    }

    [Fact]
    public async Task Report_lists_rejections_with_comment_and_a_fact_check_per_version()
    {
        await using var fixture = new RunFixture();
        var clock = new TestClock(RunFixture.Now);

        var result = await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Reject("Bitte kürzer."), ApprovalChoice.Approve), clock);

        var report = Report(fixture, result.RunId);
        Assert.Equal(
            [(false, "Bitte kürzer."), (true, null)],
            report.GetProperty("approvals").EnumerateArray().Select(approval => (approval.GetProperty("approved").GetBoolean(), approval.GetProperty("comment").GetString())));
        Assert.Equal([0, 1], report.GetProperty("fact_checks").EnumerateArray().Select(check => check.GetProperty("rejection").GetInt32()));
        Assert.Contains(report.GetProperty("steps").EnumerateArray(), step => step.GetProperty("name").GetString() == "factcheck nach Ablehnung 1");
        Assert.Equal(8, report.GetProperty("usage").GetProperty("llm_calls").GetInt32());
    }

    [Fact]
    public async Task Without_approval_no_file_is_written()
    {
        await using var fixture = new RunFixture();
        var clock = new TestClock(RunFixture.Now);

        var waiting = await StartAsync(fixture, NoApprovalPrompt.Instance, clock);
        var rejected = await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Reject("Nein.")), clock, null, ("WEIBEL_MAX_REJECTIONS", "1"));
        var budget = await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Approve), clock, null, ("WEIBEL_BUDGET_MAX_LLM_CALLS", "5"));
        var failing = new FakeChatClient(RunFixture.Draft()) { Failure = new InvalidOperationException("kaputt") };
        var failed = await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Approve), clock, RunFixture.Backends(failing));

        Assert.Equal(
            [RunStatus.AwaitingApproval, RunStatus.Rejected, RunStatus.BudgetExceeded, RunStatus.Failed],
            new[] { waiting, rejected, budget, failed }.Select(result => result.Status));
        Assert.All(new[] { waiting, rejected, budget, failed }, result =>
        {
            Assert.Empty(Written(fixture, result.RunId));
            Assert.Null(result.Outputs);
        });
    }

    [Fact]
    public async Task Writing_the_output_is_a_span_of_the_run()
    {
        await using var fixture = new RunFixture();
        using var recorder = new ActivityRecorder();

        using (WeibelTelemetry.Source.StartActivity("test.run"))
        {
            await StartAsync(fixture, new ScriptedPrompt(ApprovalChoice.Approve), new TestClock(RunFixture.Now));
        }

        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "test.run");
        var output = Assert.Single(recorder.Completed, activity => activity.DisplayName == "output.write");
        Assert.Equal(root.TraceId, output.TraceId);
        Assert.Equal(true, output.GetTagItem("weibel.output.travel_event"));
    }

    /// <summary>Every backend of the fixture, with each model call taking 10 s on the test clock.</summary>
    private static AgentBackends Clocked(TestClock clock) => new(
        new ClockedChatClient(RunFixture.Research(), clock),
        new ClockedChatClient(RunFixture.Travel(), clock),
        new ClockedChatClient(RunFixture.Author(), clock),
        new ClockedChatClient(RunFixture.Reviewer(), clock));

    private sealed class ClockedChatClient(IChatClient inner, TestClock clock) : DelegatingChatClient(inner)
    {
        public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken);
            clock.Advance(TimeSpan.FromSeconds(10));
            return response;
        }
    }

    /// <summary>A human who takes <paramref name="wait"/> to decide, and then decides later.</summary>
    private sealed class WaitingPrompt(TestClock clock, TimeSpan wait) : IApprovalPrompt
    {
        public ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken)
        {
            clock.Advance(wait);
            return ValueTask.FromResult(ApprovalChoice.Later);
        }
    }
}

/// <summary>A clock that only moves when told to; its timestamps follow the same time.</summary>
internal sealed class TestClock(DateTimeOffset start) : TimeProvider
{
    private long ticks = start.UtcTicks;

    public void Advance(TimeSpan by) => Interlocked.Add(ref ticks, by.Ticks);

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);

    public override long GetTimestamp() => Interlocked.Read(ref ticks);

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override TimeZoneInfo LocalTimeZone => SwissTime.Zone;
}
