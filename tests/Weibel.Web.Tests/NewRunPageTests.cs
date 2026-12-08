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
using Weibel.Web.Health;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Intake;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Page «Neuer Lauf» (spec 002, task 1.1, AK-1.1 to AK-1.4) with a fixed clock, against the mocks, without cost.</summary>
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
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("li[data-server]").Count), TimeSpan.FromSeconds(20));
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

    private IntakeResult Intake(BriefingInput input) =>
        new Intake(Clock, fixture.Configuration().Workflow).Validate(input);

    [Fact]
    public void The_form_has_every_field_with_its_label_and_the_defaults()
    {
        var page = Render();

        Assert.Equal("date", page.Find("#datum").GetAttribute("type"));
        Assert.Equal("2026-12-08", page.Find("#datum").GetAttribute("value"));
        Assert.Equal("time", page.Find("#uhrzeit").GetAttribute("type"));
        Assert.Equal("10:00", page.Find("#uhrzeit").GetAttribute("value"));
        Assert.Equal("Bern", page.Find("#ziel").GetAttribute("value"));
        Assert.Equal("de", page.Find("#sprache").GetAttribute("value"));
        Assert.Equal("30", page.Find("#puffer").GetAttribute("value"));
        Assert.Null(page.Find("details").GetAttribute("open"));
        foreach (var id in new[] { "datum", "uhrzeit", "startort", "thema", "geschaeft", "ziel", "sprache", "puffer" })
        {
            Assert.Single(page.FindAll($"label[for={id}]"));
        }

        Assert.Contains("uhrzeit-hinweis", page.Find("#uhrzeit").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Contains("Europe/Zurich", page.Find("#uhrzeit-hinweis").TextContent, StringComparison.Ordinal);
        Assert.Contains("thema-hinweis", page.Find("#geschaeft").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Contains("die Geschäftsnummer hat Vorrang", page.Find("#thema-hinweis").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_inputs_show_the_messages_of_the_intake_at_their_fields_and_nothing_starts()
    {
        var page = Render();

        await Set(page, "datum", "2026-12-01");
        await Set(page, "startort", "bern");
        await Set(page, "geschaeft", "1234");
        await Submit(page);

        var expected = Intake(new BriefingInput { Date = "2026-12-01", Time = "10:00", From = "bern", BusinessNumber = "1234", Language = "de", BufferMinutes = 30 });
        Assert.Equal(3, expected.FieldErrors.Count);
        Assert.Equal(expected.FieldErrors.Single(e => e.Field == IntakeField.Date).Message, ErrorAt(page, "datum"));
        Assert.Equal(expected.FieldErrors.Single(e => e.Field == IntakeField.From).Message, ErrorAt(page, "startort"));
        Assert.Equal(expected.FieldErrors.Single(e => e.Field == IntakeField.BusinessNumber).Message, ErrorAt(page, "geschaeft"));
        Assert.Null(ErrorAt(page, "uhrzeit"));
        Assert.Null(ErrorAt(page, "thema"));

        Assert.Equal("true", page.Find("#datum").GetAttribute("aria-invalid"));
        Assert.Contains("datum-fehler", page.Find("#datum").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Null(page.Find("#uhrzeit").GetAttribute("aria-invalid"));
        Assert.Empty(page.Find("[role=status]").TextContent.Trim());
        Assert.Equal("datum", FocusedInput(page));
    }

    [Fact]
    public async Task Without_topic_and_business_number_the_message_is_at_the_topic()
    {
        var page = Render();

        await Set(page, "startort", "Muri bei Bern");
        await Submit(page);

        Assert.Equal("Thema oder Geschäftsnummer angeben.", ErrorAt(page, "thema"));
        Assert.Null(ErrorAt(page, "geschaeft"));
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
        Assert.NotNull(page.Find("details").GetAttribute("open"));
        Assert.Equal("puffer", FocusedInput(page));

        await Set(page, "puffer", "200");
        Assert.Equal(Intake(new BriefingInput { BufferMinutes = 200 }).FieldErrors.Single(e => e.Field == IntakeField.Buffer).Message, ErrorAt(page, "puffer"));
    }

    [Fact]
    public async Task Valid_inputs_start_a_run_and_lead_to_its_page()
    {
        var page = Render();

        await Set(page, "startort", "Muri bei Bern");
        await Set(page, "thema", "Ausbau Bahninfrastruktur");
        await Submit(page);

        var navigation = context.Services.GetRequiredService<NavigationManager>();
        var match = System.Text.RegularExpressions.Regex.Match(navigation.Uri, "/runs/(?<id>[^/]+)$");
        Assert.True(match.Success, navigation.Uri);
        Assert.True(RunId.TryParse(match.Groups["id"].Value, out var runId));
        Assert.NotNull(coordinator!.Get(runId));
        Assert.Empty(page.FindAll("[aria-invalid=true]"));
        await RunCoordinatorTests.EndOf(coordinator, runId);
    }

    [Fact]
    public async Task While_the_allowed_number_of_runs_works_the_form_names_the_run_and_cannot_start()
    {
        var gate = new GateChatClient(RunFixture.Author());
        var page = Render(RunCoordinatorTests.Waiting(gate));
        var runId = (await coordinator!.StartAsync(RunCoordinatorTests.Input, Xunit.TestContext.Current.CancellationToken)).RunId!;

        page.WaitForAssertion(() => Assert.NotNull(page.Find("button[type=submit]").GetAttribute("disabled")));
        Assert.Contains("Es läuft schon ein Lauf", page.Find("#kein-lauf").TextContent, StringComparison.Ordinal);
        Assert.Equal($"runs/{runId}", page.Find("#kein-lauf a").GetAttribute("href"));
        Assert.Equal("kein-lauf", page.Find("button[type=submit]").GetAttribute("aria-describedby"));

        gate.Open();
        await RunCoordinatorTests.EndOf(coordinator, runId);

        page.WaitForAssertion(() => Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled")));
        Assert.Empty(page.FindAll("#kein-lauf"));
    }

    [Fact]
    public void Both_servers_reachable_the_budget_and_the_subscription_backend_are_shown()
    {
        var page = RenderWithServers();

        var conditions = page.Find("section[aria-labelledby=vor-dem-start]").TextContent;
        Assert.Contains("Parlament-RAG erreichbar", conditions, StringComparison.Ordinal);
        Assert.Contains("Perron erreichbar", conditions, StringComparison.Ordinal);
        Assert.Contains("höchstens 1.50 USD und 40 LLM-Aufrufe", conditions, StringComparison.Ordinal);
        Assert.Contains("Claude-Abo über die Claude-Code-CLI. Die Kosten sind geschätzt", conditions, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
    }

    [Fact]
    public void The_api_backend_and_a_changed_budget_are_shown_as_configured()
    {
        var page = Render(("WEIBEL_LLM_BACKEND", "api"), ("ANTHROPIC_API_KEY", "sk-test"), ("WEIBEL_BUDGET_MAX_COST_USD", "2.5"), ("WEIBEL_BUDGET_MAX_LLM_CALLS", "12"));

        var conditions = page.Find("section[aria-labelledby=vor-dem-start]").TextContent;
        Assert.Contains("höchstens 2.50 USD und 12 LLM-Aufrufe", conditions, StringComparison.Ordinal);
        Assert.Contains("Anthropic API mit API-Key", conditions, StringComparison.Ordinal);
        Assert.DoesNotContain("geschätzt", conditions, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_parlament_the_run_would_only_plan_the_journey()
    {
        var page = RenderWithServers(("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()));

        var parlament = page.Find("li[data-server=parlament]").TextContent;
        Assert.Contains("Parlament-RAG nicht erreichbar", parlament, StringComparison.Ordinal);
        Assert.Contains("Der Lauf geht ohne Recherche weiter (nur Anreise).", parlament, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
    }

    [Fact]
    public void Without_perron_the_run_would_go_on_without_the_journey()
    {
        var page = RenderWithServers(("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        var perron = page.Find("li[data-server=perron]").TextContent;
        Assert.Contains("Perron nicht erreichbar", perron, StringComparison.Ordinal);
        Assert.Contains("Der Lauf geht ohne Anreise weiter.", perron, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
    }

    [Fact]
    public void Without_both_servers_no_run_can_start()
    {
        var page = RenderWithServers(
            ("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()),
            ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        var conditions = page.Find("section[aria-labelledby=vor-dem-start]").TextContent;
        Assert.Contains(ServerOutage.NoBriefing, conditions, StringComparison.Ordinal);
        Assert.DoesNotContain("geht ohne", conditions, StringComparison.Ordinal);
        Assert.NotNull(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Equal("kein-lauf", page.Find("button[type=submit]").GetAttribute("aria-describedby"));
        Assert.StartsWith("Kein Lauf möglich", page.Find("#kein-lauf").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_ready_model_is_shown_before_the_start()
    {
        // Spec 003, AK-6.1.
        var page = RenderWithServers();

        page.WaitForAssertion(() => Assert.Equal("ready", page.Find("[data-llm]").GetAttribute("data-llm")));
        Assert.Contains($"Claude-Abo bereit (Claude-Code-CLI {FakeModelReadiness.Version})", page.Find("[data-llm]").TextContent, StringComparison.Ordinal);
        Assert.Null(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Empty(page.FindAll("#kein-lauf"));
    }

    [Fact]
    public void Without_a_ready_model_no_run_can_start_and_the_page_says_what_to_do()
    {
        // Spec 003, AK-6.2: in the container there is no Claude Code CLI.
        model = FakeModelReadiness.MissingInContainer();
        var page = RenderWithServers();

        page.WaitForAssertion(() => Assert.Equal("not-ready", page.Find("[data-llm]").GetAttribute("data-llm")));
        var message = LlmReadiness.ContainerMessage.Replace("`", "", StringComparison.Ordinal);
        Assert.Contains(message, page.Find("[data-llm]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(page.Find("button[type=submit]").GetAttribute("disabled"));
        Assert.Equal("kein-lauf", page.Find("button[type=submit]").GetAttribute("aria-describedby"));
        Assert.Equal($"Kein Lauf möglich: {message}", page.Find("#kein-lauf").TextContent.Trim());
        Assert.Equal(["dotnet run --project src/Weibel.Web", "api"], page.FindAll("#kein-lauf code").Select(code => code.TextContent));
    }
}
