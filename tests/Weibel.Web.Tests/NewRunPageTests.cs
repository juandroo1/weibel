using AngleSharp.Dom;

using Bunit;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Components.Pages;
using Weibel.Web.Forms;
using Weibel.Web.Health;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>
/// Page «Neues Briefing» (spec 002, task 1.1, AK-1.1 to AK-1.4; spec 003, task 1.1, AK-3.1 to AK-3.4, AK-5.1, AK-5.2)
/// with a fixed clock, against the mocks, without cost.
/// </summary>
public sealed class NewRunPageTests : IAsyncDisposable
{
    /// <summary>Monday, 7 December 2026, 09:00 in Zurich.</summary>
    private static readonly FixedTimeProvider Clock = new(new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.FromHours(1)));

    private readonly RunFixture fixture = new();
    private readonly BunitContext context = new();
    private RunCoordinator? coordinator;

    /// <summary>Readiness of the language model for the page; null: ready.</summary>
    private LlmReadiness? model;

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.StopAsync(CancellationToken.None);
            coordinator.Dispose();
        }

        await fixture.DisposeAsync();
    }

    private IRenderedComponent<NewRun> Render(params (string Name, string? Value)[] variables) => Render(null, variables);

    private IRenderedComponent<NewRun> Render(AgentBackends? backends, params (string Name, string? Value)[] variables)
    {
        var settings = WebSettings.Load(TestConfiguration.From(fixture.Variables(variables)), inContainer: false);
        coordinator ??= RunCoordinatorTests.Coordinator(fixture, backends, variables);
        context.Services.AddSingleton(coordinator);
        context.Services.AddSingleton(fixture.Store);
        context.Services.AddSingleton(new RunOverview(fixture.Store, coordinator));
        context.Services.AddSingleton(settings);
        context.Services.AddSingleton<TimeProvider>(Clock);
        context.Services.AddSingleton(new McpServerCheck(fixture.Http));
        context.Services.AddSingleton<McpStatus>();
        context.Services.AddSingleton(model ?? FakeModelReadiness.Ready());
        context.Services.AddSingleton<LlmStatus>();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context.Render<NewRun>();
    }

    private IRenderedComponent<NewRun> RenderWithServers(params (string Name, string? Value)[] variables)
    {
        var page = Render(variables);
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-server]").Count), TimeSpan.FromSeconds(20));
        return page;
    }

    /// <summary>Find and change in one step on the renderer: the server status may render the page in between.</summary>
    private static Task Set(IRenderedComponent<NewRun> page, string id, string value) =>
        page.InvokeAsync(() => page.Find($"#{id}").ChangeAsync(new ChangeEventArgs { Value = value }));

    private static Task Submit(IRenderedComponent<NewRun> page) =>
        page.InvokeAsync(() => page.Find("form").SubmitAsync());

    /// <summary>Id of the input that got the focus (bUnit does not write the references of inputs into the markup).</summary>
    private string? FocusedInput(IRenderedComponent<NewRun> page)
    {
        var target = Assert.IsType<ElementReference>(context.JSInterop.VerifyFocusAsyncInvoke().Arguments[0]);
        return page.FindComponents<InputText>()
            .Where(input => input.Instance.Element?.Id == target.Id)
            .Select(input => input.Instance.AdditionalAttributes?["id"] as string)
            .SingleOrDefault();
    }

    private static string? ErrorAt(IRenderedComponent<NewRun> page, string id) =>
        page.FindAll($"#{id}-fehler").SingleOrDefault()?.TextContent.Trim();

    /// <summary>Type into an input without leaving it (oninput), as the detection of the shared field sees it.</summary>
    private static Task Type(IRenderedComponent<NewRun> page, string id, string value) =>
        page.InvokeAsync(() => page.Find($"#{id}").InputAsync(new ChangeEventArgs { Value = value }));

    private static string Readiness(IRenderedComponent<NewRun> page, string name) =>
        page.FindAll("[data-testid=bereit] li").Single(item => item.TextContent.Contains(name, StringComparison.Ordinal)).GetAttribute("data-state")!;

    private static string Technical(IRenderedComponent<NewRun> page) => page.Find("[data-testid=technisch]").TextContent;

    private IntakeResult Intake(BriefingInput input) =>
        new Intake(Clock, fixture.Configuration().Workflow).Validate(input);

    [Fact]
    public void The_form_groups_every_field_with_its_label_and_the_defaults()
    {
        var page = Render();

        Assert.Equal(["1Wann", "2Woher", "3Worum es geht"], page.FindAll("form legend").Select(legend => legend.TextContent.Trim()));
        Assert.Equal("date", page.Find("#datum").GetAttribute("type"));
        Assert.Equal("2026-12-08", page.Find("#datum").GetAttribute("value"));
        Assert.Equal("time", page.Find("#uhrzeit").GetAttribute("type"));
        Assert.Equal("10:00", page.Find("#uhrzeit").GetAttribute("value"));
        Assert.Equal("Bern", page.Find("#ziel").GetAttribute("value"));
        Assert.Equal("de", page.Find("#sprache").GetAttribute("value"));
        Assert.Equal("30", page.Find("#puffer").GetAttribute("value"));
        Assert.Null(page.Find("#weitere-angaben").GetAttribute("open"));
        // The same chevron as every other part that opens (task 2.1, finding 5).
        Assert.NotNull(page.Find("#weitere-angaben > summary svg"));
        foreach (var id in new[] { "datum", "uhrzeit", "startort", "thema", "ziel", "sprache", "puffer" })
        {
            Assert.Single(page.FindAll($"label[for={id}]"));
        }

        Assert.Empty(page.FindAll("#geschaeft"));
        Assert.Equal("Thema oder Geschäftsnummer", page.Find("label[for=thema]").TextContent);
        Assert.Contains("uhrzeit-hinweis", page.Find("#uhrzeit").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Equal("Schweizer Zeit", page.Find("#uhrzeit-hinweis").TextContent);
        Assert.Equal("thema-hinweis thema-erkannt", page.Find("#thema").GetAttribute("aria-describedby"));
        Assert.Equal("Briefing erstellen", page.Find("button[type=submit]").TextContent);
        Assert.Contains("knopf-haupt", page.Find("button[type=submit]").ClassList);
    }

    [Theory]
    [InlineData("24.012", "Geschäftsnummer erkannt", "Erkannt: Geschäftsnummer 24.012")]
    [InlineData("  23.4010 ", "Geschäftsnummer erkannt", "Erkannt: Geschäftsnummer 23.4010")]
    [InlineData("Ausbau Bahninfrastruktur", "Thema erkannt", "Erkannt: Thema")]
    [InlineData("13. AHV-Rente", "Thema erkannt", "Erkannt: Thema")]
    public async Task While_typing_the_field_shows_what_it_recognised(string typed, string badge, string spoken)
    {
        var page = Render();

        await Type(page, "thema", typed);

        Assert.Equal(badge, page.Find("[data-testid=erkannt]").TextContent);
        Assert.Equal("true", page.Find("[data-testid=erkannt]").GetAttribute("aria-hidden"));
        Assert.Equal(spoken, page.Find("#thema-erkannt").TextContent);
        Assert.Null(ErrorAt(page, "thema"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("24.12")]
    public async Task Nothing_is_recognised_while_the_field_is_empty_or_the_number_is_incomplete(string typed)
    {
        var page = Render();

        await Type(page, "thema", typed);

        Assert.Empty(page.FindAll("[data-testid=erkannt]"));
        Assert.Empty(page.Find("#thema-erkannt").TextContent);
    }

    [Fact]
    public async Task A_number_in_another_format_is_no_topic_and_says_how_a_business_number_looks()
    {
        var page = Render();

        await Set(page, "startort", "Muri bei Bern");
        await Set(page, "thema", "24.12");

        Assert.Equal("Geschäftsnummern haben die Form 24.012.", ErrorAt(page, "thema"));
        Assert.Equal("true", page.Find("#thema").GetAttribute("aria-invalid"));

        await Submit(page);

        Assert.Equal("Geschäftsnummern haben die Form 24.012.", ErrorAt(page, "thema"));
        Assert.Empty(coordinator!.ActiveRuns);
        Assert.Equal("thema", FocusedInput(page));
    }

    [Fact]
    public async Task Invalid_inputs_show_the_messages_of_the_intake_at_their_fields_and_nothing_starts()
    {
        var page = Render();

        await Set(page, "datum", "2026-12-01");
        await Set(page, "startort", "bern");
        await Submit(page);

        var expected = Intake(new BriefingInput { Date = "2026-12-01", Time = "10:00", From = "bern", Language = "de", BufferMinutes = 30 });
        Assert.Equal(3, expected.FieldErrors.Count);
        Assert.Equal(expected.FieldErrors.Single(e => e.Field == IntakeField.Date).Message, ErrorAt(page, "datum"));
        Assert.Equal(expected.FieldErrors.Single(e => e.Field == IntakeField.From).Message, ErrorAt(page, "startort"));
        Assert.Equal(expected.FieldErrors.Single(e => e.Field == IntakeField.Topic).Message, ErrorAt(page, "thema"));
        Assert.Null(ErrorAt(page, "uhrzeit"));

        Assert.Equal("true", page.Find("#datum").GetAttribute("aria-invalid"));
        Assert.Contains("datum-fehler", page.Find("#datum").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Contains("thema-fehler", page.Find("#thema").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Null(page.Find("#uhrzeit").GetAttribute("aria-invalid"));
        Assert.Empty(page.Find("[role=status]").TextContent.Trim());
        Assert.Equal("datum", FocusedInput(page));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task Without_topic_and_business_number_the_message_is_at_the_shared_field()
    {
        var page = Render();

        await Set(page, "startort", "Muri bei Bern");
        await Submit(page);

        Assert.Equal("Thema oder Geschäftsnummer angeben.", ErrorAt(page, "thema"));
    }

    [Fact]
    public async Task After_leaving_a_field_only_edited_fields_show_their_messages()
    {
        var page = RenderWithServers();

        await Set(page, "startort", "Bern");

        Assert.Equal("Startort und Zielhaltestelle sind gleich (Bern).", ErrorAt(page, "startort"));
        Assert.Null(ErrorAt(page, "thema"));

        await Set(page, "startort", "Muri bei Bern");

        Assert.Null(ErrorAt(page, "startort"));
    }

    [Fact]
    public async Task A_time_in_the_gap_of_the_switch_to_summer_time_is_an_error_of_the_time()
    {
        var page = Render();

        await Set(page, "datum", "2027-03-28");
        await Set(page, "uhrzeit", "02:30");

        Assert.Equal("Die Uhrzeit 02:30 gibt es am 2027-03-28 in der Schweiz nicht (Umstellung auf Sommerzeit).", ErrorAt(page, "uhrzeit"));
        Assert.Null(ErrorAt(page, "datum"));
    }

    [Fact]
    public async Task An_invalid_optional_field_opens_the_details_and_gets_the_focus()
    {
        var page = Render();

        await Set(page, "startort", "Muri bei Bern");
        await Set(page, "thema", "Ausbau Bahninfrastruktur");
        await Set(page, "puffer", "12.5");
        await Submit(page);

        Assert.Equal("Puffer muss eine ganze Zahl von 0 bis 180 Minuten sein.", ErrorAt(page, "puffer"));
        Assert.NotNull(page.Find("#weitere-angaben").GetAttribute("open"));
        Assert.Equal("puffer", FocusedInput(page));

        await Set(page, "puffer", "200");
        Assert.Equal(Intake(new BriefingInput { BufferMinutes = 200 }).FieldErrors.Single(e => e.Field == IntakeField.Buffer).Message, ErrorAt(page, "puffer"));
    }

    [Theory]
    [InlineData("Ausbau Bahninfrastruktur", "Ausbau Bahninfrastruktur", null)]
    [InlineData(" 24.012 ", null, "24.012")]
    public async Task Valid_inputs_start_a_briefing_with_topic_or_business_number_and_lead_to_its_page(string subject, string? topic, string? business)
    {
        var page = Render();

        await Set(page, "startort", "Muri bei Bern");
        await Set(page, "thema", subject);
        await Submit(page);

        var navigation = context.Services.GetRequiredService<NavigationManager>();
        var match = System.Text.RegularExpressions.Regex.Match(navigation.Uri, "/runs/(?<id>[^/]+)$");
        Assert.True(match.Success, navigation.Uri);
        Assert.True(RunId.TryParse(match.Groups["id"].Value, out var runId));
        Assert.NotNull(coordinator!.Get(runId));
        Assert.Empty(page.FindAll("[aria-invalid=true]"));
        await RunCoordinatorTests.EndOf(coordinator, runId);

        // The subject of a run is its business number or its topic (BriefingRequest.Subject); which of the two the form
        // sends is checked in NewRunFormTests.
        var record = await fixture.Store.LoadAsync(runId, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(topic ?? business, record!.Subject);
    }

    [Fact]
    public async Task While_the_allowed_number_of_briefings_works_the_form_links_it_and_cannot_start()
    {
        var gate = new GateChatClient(RunFixture.Author());
        var page = Render(RunCoordinatorTests.Waiting(gate));
        var runId = (await coordinator!.StartAsync(RunCoordinatorTests.Input, Xunit.TestContext.Current.CancellationToken)).RunId!;

        page.WaitForAssertion(() => Assert.NotNull(page.Find("button[type=submit]").GetAttribute("disabled")));
        Assert.Contains("Es wird schon ein Briefing erstellt.", page.Find("#kein-start").TextContent, StringComparison.Ordinal);
        Assert.Equal($"runs/{runId}", page.Find("#kein-start a").GetAttribute("href"));
        Assert.Equal("Zum Briefing in Arbeit", page.Find("#kein-start a").TextContent);
        Assert.Equal("kein-start", page.Find("button[type=submit]").GetAttribute("aria-describedby"));
        Assert.Empty(Blocklist.Words(page.Markup));

        gate.Open();
        await RunCoordinatorTests.EndOf(coordinator, runId);

        page.WaitForAssertion(() => Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled")));
        Assert.Empty(page.FindAll("#kein-start"));
    }

    [Fact]
    public void Both_servers_and_the_model_ready_the_budget_and_backend_only_under_technical_details()
    {
        var page = RenderWithServers();

        page.WaitForAssertion(() => Assert.Equal("ready", Readiness(page, "Sprachmodell")));
        Assert.Equal("ready", Readiness(page, "Parlamentsdaten"));
        Assert.Equal("ready", Readiness(page, "Fahrplan"));
        Assert.Equal("Bereit für ein Briefing", page.Find("#bereit").TextContent);

        var technical = page.Find("[data-testid=technisch]");
        Assert.True(technical.HasAttribute("data-technisch"));
        Assert.False(technical.HasAttribute("open"));
        Assert.Contains("Parlament-RAG erreichbar", technical.TextContent, StringComparison.Ordinal);
        Assert.Contains("Perron erreichbar", technical.TextContent, StringComparison.Ordinal);
        Assert.Contains("höchstens 1.50 USD und 40 LLM-Aufrufe", technical.TextContent, StringComparison.Ordinal);
        Assert.Contains("Claude-Abo über die Claude-Code-CLI. Die Kosten sind geschätzt", technical.TextContent, StringComparison.Ordinal);
        Assert.Contains($"Claude-Abo bereit (Claude-Code-CLI {FakeModelReadiness.Version})", technical.TextContent, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Empty(page.FindAll("#kein-start"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public void The_api_backend_and_a_changed_budget_are_shown_as_configured()
    {
        var page = Render(("WEIBEL_LLM_BACKEND", "api"), ("ANTHROPIC_API_KEY", "sk-test"), ("WEIBEL_BUDGET_MAX_COST_USD", "2.5"), ("WEIBEL_BUDGET_MAX_LLM_CALLS", "12"));

        var technical = Technical(page);
        Assert.Contains("höchstens 2.50 USD und 12 LLM-Aufrufe", technical, StringComparison.Ordinal);
        Assert.Contains("Anthropic API mit API-Key", technical, StringComparison.Ordinal);
        Assert.DoesNotContain("geschätzt", technical, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_parlament_the_briefing_would_only_plan_the_journey()
    {
        var page = RenderWithServers(("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()));

        Assert.Equal("not-ready", Readiness(page, "Parlamentsdaten"));
        Assert.Equal("false", page.FindAll("[data-testid=bereit] li").Single(item => item.TextContent.Contains("Parlamentsdaten", StringComparison.Ordinal)).GetAttribute("data-blocking"));
        Assert.Contains(StartReadiness.WithoutParlament, page.Find("[data-testid=bereit]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Parlament-RAG nicht erreichbar", page.Find("dd[data-server=parlament]").TextContent, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public void Without_perron_the_briefing_would_go_on_without_the_journey()
    {
        var page = RenderWithServers(("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        Assert.Equal("not-ready", Readiness(page, "Fahrplan"));
        Assert.Contains(StartReadiness.WithoutTimetable, page.Find("[data-testid=bereit]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Perron nicht erreichbar", page.Find("dd[data-server=perron]").TextContent, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
    }

    [Fact]
    public void Without_both_servers_no_briefing_can_start()
    {
        var page = RenderWithServers(
            ("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()),
            ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        var readiness = page.Find("[data-testid=bereit]").TextContent;
        Assert.DoesNotContain(StartReadiness.WithoutParlament, readiness, StringComparison.Ordinal);
        Assert.DoesNotContain(StartReadiness.WithoutTimetable, readiness, StringComparison.Ordinal);
        Assert.All(page.FindAll("[data-testid=bereit] li[data-state=not-ready]"), item => Assert.Equal("true", item.GetAttribute("data-blocking")));
        Assert.NotNull(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Equal("kein-start", page.Find("button[type=submit]").GetAttribute("aria-describedby"));
        Assert.Equal("error", page.Find("#kein-start").GetAttribute("data-notice"));
        Assert.Contains(StartReadiness.NoServer, page.Find("#kein-start").TextContent, StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public void Without_a_ready_model_no_briefing_can_start_and_the_page_says_what_to_do()
    {
        // Spec 003, AK-6.2: in the container there is no Claude Code CLI.
        model = FakeModelReadiness.MissingInContainer();
        var page = RenderWithServers();

        page.WaitForAssertion(() => Assert.Equal("not-ready", Readiness(page, "Sprachmodell")));
        Assert.Equal("not-ready", page.Find("[data-llm]").GetAttribute("data-llm"));
        Assert.Contains(LlmReadiness.ContainerMessage.Replace("`", "", StringComparison.Ordinal), Technical(page), StringComparison.Ordinal);
        Assert.NotNull(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Equal("kein-start", page.Find("button[type=submit]").GetAttribute("aria-describedby"));
        Assert.Contains(StartReadiness.ModelInContainer, page.Find("#kein-start").TextContent, StringComparison.Ordinal);
        Assert.Contains(StartReadiness.ModelInContainer, page.Find("[data-testid=bereit]").TextContent, StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public void The_empty_page_keeps_to_the_glossary()
    {
        var page = RenderWithServers();

        Assert.Empty(Blocklist.Words(page.Markup));
    }
}
