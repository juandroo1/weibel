using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>
/// The variants <c>single-agent</c> and <c>workflow-no-reviewer</c> (plan.md, section 1) in the same frame as
/// <c>workflow</c>: fact check, approval, checkpoints and output; against the mocks with fake models, without cost.
/// </summary>
[Collection(nameof(ActivityTests))]
public class VariantRunTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ChatResponse Json(object value) => FakeChatClient.Text(JsonSerializer.Serialize(value));

    private static object Tram(string departure, string arrival) => new
    {
        departure = $"2026-12-08T{departure}",
        arrival = $"2026-12-08T{arrival}",
        from = "Muri bei Bern",
        to = "Bern",
        transfers = 0,
        legs = new[] { new { kind = "ride", line = "T 6", from = "Muri bei Bern", departure = $"2026-12-08T{departure}", departure_platform = "A", to = "Bern, Bahnhof", arrival = $"2026-12-08T{arrival}", arrival_platform = "C" } },
    };

    private static object Sentences(params (string Text, string Source)[] sentences) =>
        new[] { new { sentences = sentences.Select(sentence => new { text = sentence.Text, sources = new[] { sentence.Source } }).ToArray() } };

    /// <summary>The single agent: searches, plans the trip, then answers with briefing and travel plan.</summary>
    private static FakeChatClient Single(string source = RunFixture.Source, params ChatResponse[] revisions) => new([
        FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = "Ausbau der Bahninfrastruktur", ["council"] = "NR", ["limit"] = 10 }),
        FakeChatClient.ToolCall("plan_trip", new Dictionary<string, object?> { ["from"] = "Muri bei Bern", ["to"] = "Bern", ["datetime"] = "2026-12-08T09:30", ["time_is"] = "arrival" }, "call-2"),
        Json(new
        {
            about = Array.Empty<object>(),
            status = Array.Empty<object>(),
            positions = Sentences((RunFixture.Sentence, source)),
            open_points = Array.Empty<object>(),
            gaps = Array.Empty<string>(),
            recommended = Tram("09:16", "09:29"),
            alternative = Tram("09:06", "09:19"),
            notes = Array.Empty<string>(),
        }),
        .. revisions]);

    private static ChatResponse Revised(string sentence = RunFixture.Sentence) =>
        Json(new { about = Array.Empty<object>(), status = Array.Empty<object>(), positions = Sentences((sentence, RunFixture.Source)), open_points = Array.Empty<object>() });

    /// <summary>Fakes for the roles of the workflow that the single agent must never call.</summary>
    private static (FakeChatClient Research, FakeChatClient Travel, FakeChatClient Author, FakeChatClient Reviewer) Roles() =>
        (RunFixture.Research(), RunFixture.Travel(), RunFixture.Author(), RunFixture.Reviewer());

    private static async Task<RunResult> StartAsync(
        RunFixture fixture, RunVariant variant, AgentBackends backends, IApprovalPrompt prompt, string parlamentSet = RunFixture.Set, string perronSet = RunFixture.Set)
    {
        var configuration = fixture.Configuration(
            ("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint(parlamentSet).ToString()), ("PERRON_MCP_URL", fixture.Perron.Endpoint(perronSet).ToString()));
        var settings = configuration.McpSettings;
        var (parlament, parlamentError) = await TryConnectAsync(fixture, settings.Parlament, settings.Timeout);
        var (perron, perronError) = await TryConnectAsync(fixture, settings.Perron, settings.Timeout);
        await using (parlament)
        await using (perron)
        {
            var services = new RunServices(configuration, new RunBudget(configuration.Budget), backends)
            {
                ParlamentTools = parlament?.Select(McpSettings.ParlamentTools),
                PerronTools = perron?.Select(McpSettings.PerronTools),
                ParlamentError = parlamentError,
                PerronError = perronError,
                Variant = variant,
            };
            return await new BriefingRunner(fixture.Store, TimeProvider.System).StartAsync(RunId.New(TimeProvider.System), RunFixture.Request, services, prompt, "trace-1", Token);
        }
    }

    private static async Task<(McpToolSource?, string?)> TryConnectAsync(RunFixture fixture, McpServerDefinition server, TimeSpan timeout)
    {
        try
        {
            return (await McpToolSource.ConnectAsync(server, timeout, null, fixture.Http(server), Token), null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return (null, exception.Message);
        }
    }

    private static JsonElement Report(RunFixture fixture, RunResult result) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(result.RunId), RunOutput.ReportFile))).RootElement;

    private static Dictionary<string, int> Calls(JsonElement report) =>
        report.GetProperty("agents").EnumerateArray().ToDictionary(agent => agent.GetProperty("agent").GetString()!, agent => agent.GetProperty("llm_calls").GetInt32());

    [Fact]
    public async Task Single_agent_writes_and_plans_alone_in_the_same_frame()
    {
        await using var fixture = new RunFixture();
        var (research, travel, author, reviewer) = Roles();
        var single = Single();
        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);

        var result = await StartAsync(fixture, RunVariant.SingleAgent, new AgentBackends(research, travel, author, reviewer, single), prompt);

        Assert.Equal(RunStatus.Approved, result.Status);
        Assert.All(new[] { research, travel, author, reviewer }, role => Assert.Empty(role.Requests));
        var offered = single.Requests[0].Options?.Tools?.Select(tool => tool.Name).Order(StringComparer.Ordinal);
        Assert.Equal(["find_stops", "get_business", "get_departures", "get_document", "plan_trip", "search_debates"], offered);

        var markdown = Assert.Single(prompt.Requests).Markdown;
        Assert.Contains("David Roth (S, NR) nannte die Schweiz am 26.02.2024 ein stolzes Eisenbahnland [1].", markdown, StringComparison.Ordinal);
        Assert.Contains("**Empfehlung:** ab 08.12.2026 09:16 Muri bei Bern, an 09:29 Bern", markdown, StringComparison.Ordinal);
        Assert.Contains("Ohne Prüf-Agent.", markdown, StringComparison.Ordinal);

        var report = Report(fixture, result);
        Assert.Equal("single-agent", report.GetProperty("variant").GetString());
        Assert.Equal(new Dictionary<string, int> { ["single"] = 3 }, Calls(report));
        Assert.Equal(["single", "factcheck"], report.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("name").GetString()));
        Assert.Equal(RunVariant.SingleAgent, (await fixture.Store.LoadAsync(result.RunId, Token))!.Variant);
        Assert.Contains("\"variant\": \"single-agent\"", File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(result.RunId), "run.json")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Single_agent_revises_its_defects_without_tools()
    {
        await using var fixture = new RunFixture();
        var single = Single("transcript:1@de", Revised());
        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);

        var result = await StartAsync(fixture, RunVariant.SingleAgent, new AgentBackends(Single: single), prompt);

        Assert.Equal(RunStatus.Approved, result.Status);
        Assert.Contains("Revisionsrunden: 1.", prompt.Requests[0].Markdown, StringComparison.Ordinal);
        var (messages, options) = single.Requests[3];
        Assert.Empty(options?.Tools ?? []);
        var text = string.Join('\n', messages.Select(message => message.Text));
        Assert.Contains("<daten typ=\"vorherige-fassung\">", text, StringComparison.Ordinal);
        Assert.Contains("Unbekannte Quelle «transcript:1@de»", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_single_agent_run_continues_as_single_agent_in_a_new_process()
    {
        await using var fixture = new RunFixture();
        var started = await StartAsync(fixture, RunVariant.SingleAgent, new AgentBackends(Single: Single()), NoApprovalPrompt.Instance);
        var (_, _, author, reviewer) = Roles();
        var single = new FakeChatClient(Revised("David Roth (S, NR) sprach am 26.02.2024 von einem stolzen Eisenbahnland."));

        // A new process: no MCP tools and the default variant; the run keeps the variant it started with.
        var configuration = fixture.Configuration();
        var services = new RunServices(configuration, new RunBudget(configuration.Budget), new AgentBackends(Author: author, Reviewer: reviewer, Single: single));
        var prompt = new ScriptedPrompt(ApprovalChoice.Reject("Bitte anders formulieren."));
        var result = await new BriefingRunner(fixture.Store, TimeProvider.System).ResumeAsync(started.RunId, services, prompt, "trace-2", Token);

        Assert.Equal(RunStatus.AwaitingApproval, result.Status);
        Assert.Empty(author.Requests);
        Assert.Empty(reviewer.Requests);
        var (messages, options) = Assert.Single(single.Requests);
        Assert.Empty(options?.Tools ?? []);
        Assert.Contains("Bitte anders formulieren.", string.Join('\n', messages.Select(message => message.Text)), StringComparison.Ordinal);
        // The waiting version is shown again, then the revision after the rejection.
        Assert.Equal(2, prompt.Requests.Count);
        Assert.Contains("sprach am 26.02.2024 von einem stolzen Eisenbahnland", prompt.Requests[1].Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Single_agent_without_perron_has_no_travel_plan()
    {
        await using var fixture = new RunFixture();
        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);

        var result = await StartAsync(fixture, RunVariant.SingleAgent, new AgentBackends(Single: Single()), prompt, perronSet: "perron-ausfall");

        Assert.Equal(RunStatus.Approved, result.Status);
        var markdown = Assert.Single(prompt.Requests).Markdown;
        Assert.Contains("> **Achtung:** Perron war nicht erreichbar.", markdown, StringComparison.Ordinal);
        Assert.Contains("Keine Anreise: Perron war nicht erreichbar.", markdown, StringComparison.Ordinal);
        Assert.Contains("ein stolzes Eisenbahnland [1].", markdown, StringComparison.Ordinal);
        var calendar = File.ReadAllText(Path.Combine(fixture.Store.RunDirectory(result.RunId), RunOutput.CalendarFile));
        Assert.Equal(1, calendar.Split("BEGIN:VEVENT").Length - 1);
    }

    [Fact]
    public async Task Single_agent_without_parlament_has_only_the_travel_plan()
    {
        await using var fixture = new RunFixture();
        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);

        var result = await StartAsync(fixture, RunVariant.SingleAgent, new AgentBackends(Single: Single()), prompt, parlamentSet: "parlament-ausfall");

        Assert.Equal(RunStatus.Approved, result.Status);
        var markdown = Assert.Single(prompt.Requests).Markdown;
        Assert.Contains("> **Achtung:** Parlament-RAG war nicht erreichbar.", markdown, StringComparison.Ordinal);
        Assert.DoesNotContain("Eisenbahnland", markdown, StringComparison.Ordinal);
        Assert.Contains("**Empfehlung:** ab 08.12.2026 09:16 Muri bei Bern", markdown, StringComparison.Ordinal);
        Assert.Contains("Faktencheck entfallen", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Workflow_without_reviewer_never_asks_the_reviewer()
    {
        await using var fixture = new RunFixture();
        var (research, travel, author, reviewer) = Roles();
        var prompt = new ScriptedPrompt(ApprovalChoice.Approve);

        var result = await StartAsync(fixture, RunVariant.WorkflowNoReviewer, new AgentBackends(research, travel, author, reviewer), prompt);

        Assert.Equal(RunStatus.Approved, result.Status);
        Assert.Empty(reviewer.Requests);
        Assert.Single(author.Requests);
        Assert.Contains("Ohne Prüf-Agent.", Assert.Single(prompt.Requests).Markdown, StringComparison.Ordinal);
        var report = Report(fixture, result);
        Assert.Equal("workflow-no-reviewer", report.GetProperty("variant").GetString());
        Assert.Equal(new Dictionary<string, int> { ["research"] = 2, ["travel"] = 2, ["author"] = 1 }, Calls(report));
    }

    [Theory]
    [InlineData("workflow", RunVariant.Workflow)]
    [InlineData("workflow-no-reviewer", RunVariant.WorkflowNoReviewer)]
    [InlineData(" Single-Agent ", RunVariant.SingleAgent)]
    public void Variant_names_are_those_of_the_evals(string text, RunVariant variant)
    {
        Assert.True(RunVariants.TryParse(text, out var parsed));
        Assert.Equal(variant, parsed);
        Assert.Equal(text.Trim().ToLowerInvariant(), parsed.Name());
        Assert.False(RunVariants.TryParse("multi", out _));
    }
}
