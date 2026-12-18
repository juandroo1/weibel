using Bunit;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Components.Layout;
using Weibel.Web.Components.Runs;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

using RunsPage = Weibel.Web.Components.Pages.Runs;

namespace Weibel.Web.Tests;

/// <summary>
/// Page «Briefings», the last briefings under the form and the counter in the navigation (spec 002, AK-4.1, AK-7.4;
/// spec 003, task 1.4, AK-2.2, AK-5.1).
/// </summary>
public sealed class RunsPageTests : IAsyncDisposable
{
    private readonly RunFixture fixture = new();
    private readonly BunitContext context = new();
    private readonly GateChatClient gate = new(RunFixture.Author());
    private RunCoordinator? coordinator;

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        gate.Open();
        if (coordinator is not null)
        {
            await coordinator.StopAsync(CancellationToken.None);
            coordinator.Dispose();
        }

        await fixture.DisposeAsync();
    }

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    /// <param name="waiting">The author waits at the gate, so a started run stays active.</param>
    private void Services(bool waiting = false)
    {
        coordinator = RunCoordinatorTests.Coordinator(fixture, waiting ? RunCoordinatorTests.Waiting(gate) : null);
        context.Services.AddSingleton(coordinator);
        context.Services.AddSingleton(fixture.Store);
        context.Services.AddSingleton(new RunOverview(fixture.Store, coordinator));
        context.Services.AddSingleton(WebSettings.Load(TestConfiguration.From(fixture.Variables((WebAuth.Variable, "local"))), inContainer: false));
        context.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(RunFixture.Now));
        context.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<RunsPage> RenderRuns(string address = "runs")
    {
        Services();
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return Loaded(context.Render<RunsPage>());
    }

    /// <summary>The component once the runs are read (the store reads files).</summary>
    private static IRenderedComponent<T> Loaded<T>(IRenderedComponent<T> component)
        where T : RunListBase
    {
        component.WaitForAssertion(() => Assert.True(component.Instance.IsLoaded));
        return component;
    }

    private static string[] Rows(IRenderedComponent<RunsPage> page) =>
        [.. page.FindAll("table tbody tr").Select(row => row.GetAttribute("data-run")!)];

    [Fact]
    public async Task All_briefings_are_listed_newest_first_with_status_subject_appointment_change_and_cost()
    {
        var old = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, "Armeebotschaft", minutesAgo: 60 * 26, cost: 0.66m, origin: RunSurface.Web);
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, "Ausbau Bahninfrastruktur", minutesAgo: 1);

        var page = RenderRuns();

        Assert.Equal([waiting.Value, old.Value], Rows(page));
        Assert.Equal(["Status", "Thema", "Termin", "Zuletzt geändert", "Kosten"], page.FindAll("thead th").Select(th => th.TextContent));
        var first = page.Find($"tr[data-run='{waiting}']");
        Assert.Equal("wartet auf dich", first.QuerySelector("[data-testid=status]")!.TextContent);
        Assert.Equal("08.12.2026 10:00", first.QuerySelector("[data-testid=termin]")!.TextContent);
        Assert.Equal($"runs/{waiting}", first.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Ausbau Bahninfrastruktur", first.QuerySelector("a")!.TextContent);
        Assert.Equal("heute 09:00", first.QuerySelector("[data-testid=geaendert]")!.TextContent);
        var second = page.Find($"tr[data-run='{old}']");
        Assert.Equal("0.66 USD (geschätzt)", second.QuerySelector("[data-testid=kosten]")!.TextContent);
        Assert.NotNull(second.QuerySelector("[data-technisch][data-testid=kosten]"));
        Assert.Equal("gestern 07:01", second.QuerySelector("[data-testid=geaendert]")!.TextContent);
        Assert.Empty(page.FindAll("[data-testid=herkunft]"));
        Assert.Equal("2 Briefings", page.Find("[data-testid=anzahl]").TextContent);
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Theory]
    [InlineData(0, "heute 09:00")]
    [InlineData(60 * 9, "heute 00:00")]
    [InlineData(60 * 9 + 1, "gestern 23:59")]
    [InlineData(60 * 24 * 3, "30.11.2026 09:00")]
    public void A_change_shows_today_yesterday_or_its_date(int minutesAgo, string expected) =>
        Assert.Equal(expected, RunListItem.When(RunFixture.Now.AddMinutes(-minutesAgo), new FixedTimeProvider(RunFixture.Now)));

    [Fact]
    public async Task The_page_has_one_main_action()
    {
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved);

        var page = RenderRuns();

        var main = Assert.Single(page.FindAll(".knopf-haupt"));
        Assert.Equal("+ Neues Briefing", main.TextContent);
        Assert.Equal("", main.GetAttribute("href"));
    }

    [Fact]
    public async Task Waiting_briefings_are_highlighted_and_not_by_colour_alone()
    {
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, minutesAgo: 1);
        var approved = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 2);

        var page = RenderRuns();

        var row = page.Find($"tr[data-run='{waiting}']");
        Assert.Equal("true", row.GetAttribute("data-waiting"));
        Assert.Contains("bg-warn-soft/50", row.ClassName, StringComparison.Ordinal);
        Assert.Contains("border-warn", row.QuerySelector("td")!.ClassName, StringComparison.Ordinal);
        Assert.Null(page.Find($"tr[data-run='{approved}']").GetAttribute("data-waiting"));
        Assert.Contains("bg-warn-soft", row.QuerySelector("[data-testid=status]")!.ClassName, StringComparison.Ordinal);
        var card = page.Find($"[data-testid=karten] li[data-run='{waiting}'] a");
        Assert.Contains("border-l-warn", card.ClassName, StringComparison.Ordinal);
        Assert.EndsWith("Lesen und entscheiden →", card.TextContent.Trim(), StringComparison.Ordinal);
        Assert.DoesNotContain("Lesen und entscheiden", page.Find($"[data-testid=karten] li[data-run='{approved}']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Briefings_without_a_result_say_why_in_plain_words()
    {
        var failed = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 1);
        var budget = await SavedRuns.SaveAsync(fixture.Store, RunStatus.BudgetExceeded, minutesAgo: 2);
        var approved = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 3);

        var page = RenderRuns();

        Assert.Equal(RunPageText.FailedTitle, page.Find($"tr[data-run='{failed}'] [data-testid=meldung]").TextContent);
        Assert.Contains("text-error", page.Find($"tr[data-run='{failed}'] [data-testid=meldung]").ClassName, StringComparison.Ordinal);
        Assert.Equal(RunPageText.BudgetTitle, page.Find($"tr[data-run='{budget}'] [data-testid=meldung]").TextContent);
        Assert.Empty(page.Find($"tr[data-run='{approved}']").QuerySelectorAll("[data-testid=meldung]"));
        Assert.Contains(RunPageText.FailedTitle, page.Find($"[data-testid=karten] li[data-run='{failed}']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_cards_for_small_screens_show_the_same_briefings()
    {
        var first = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Rejected, minutesAgo: 1);
        var second = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 2);

        var page = RenderRuns();

        Assert.Equal([first.Value, second.Value], page.FindAll("[data-testid=karten] li").Select(card => card.GetAttribute("data-run")));
        Assert.Contains("lg:hidden", page.Find("[data-testid=karten]").ClassName, StringComparison.Ordinal);
        var table = page.Find("table").ParentElement!;
        Assert.Contains("hidden", table.ClassList);
        Assert.Contains("lg:block", table.ClassList);
        Assert.Equal($"runs/{first}", page.Find($"[data-testid=karten] li[data-run='{first}'] a").GetAttribute("href"));
        Assert.Empty(page.FindAll("[data-testid=karten] [data-testid=kosten]"));
    }

    [Fact]
    public async Task The_filter_comes_from_the_address()
    {
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, minutesAgo: 1);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 2);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 3);

        var page = RenderRuns("runs?status=wartet");

        Assert.Equal([waiting.Value], Rows(page));
        Assert.Equal("1 von 3 Briefings", page.Find("[data-testid=anzahl]").TextContent);
        var pills = page.FindAll("[data-testid=filter] a");
        Assert.Equal(
            ["Alle · 3", "Wartet auf dich · 1", "In Arbeit · 0", "Freigegeben · 1", "Nicht abgeschlossen · 1"],
            pills.Select(pill => pill.TextContent));
        Assert.Equal(["runs", "runs?status=wartet", "runs?status=laeuft", "runs?status=freigegeben", "runs?status=nicht-abgeschlossen"], pills.Select(pill => pill.GetAttribute("href")));
        Assert.Equal([null, "page", null, null, null], pills.Select(pill => pill.GetAttribute("aria-current")));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task Not_finished_gathers_failed_rejected_cancelled_and_interrupted_briefings()
    {
        var failed = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 1);
        var rejected = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Rejected, minutesAgo: 2);
        var cancelled = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Cancelled, minutesAgo: 3);
        var interrupted = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Running, minutesAgo: 4);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 5);

        var page = RenderRuns("runs?status=nicht-abgeschlossen");

        Assert.Equal([failed.Value, rejected.Value, cancelled.Value, interrupted.Value], Rows(page));
    }

    [Fact]
    public async Task A_filter_of_spec_002_still_works_and_shows_as_its_own_choice()
    {
        var rejected = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Rejected, minutesAgo: 1);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 2);

        var page = RenderRuns("runs?status=abgelehnt");

        Assert.Equal([rejected.Value], Rows(page));
        var current = page.Find("[data-testid=filter] a[aria-current=page]");
        Assert.Equal("Abgelehnt · 1", current.TextContent);
        Assert.Equal(6, page.FindAll("[data-testid=filter] a").Count);
    }

    [Fact]
    public async Task A_filter_without_briefings_says_so_and_links_to_all()
    {
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved);

        var page = RenderRuns("runs?status=wartet");

        Assert.Equal("Keine Briefings mit Status «wartet auf dich».", page.Find("[data-testid=leer] p").TextContent);
        Assert.Equal("runs", page.Find("[data-testid=leer] a").GetAttribute("href"));
        Assert.Equal("Alle Briefings zeigen", page.Find("[data-testid=leer] a").TextContent);
        Assert.Empty(page.FindAll("table"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public void Without_briefings_the_page_says_how_to_start()
    {
        var page = RenderRuns();

        Assert.Equal("Noch keine Briefings.", page.Find("[data-testid=keine] p").TextContent);
        // One main action (AK-2.2; task 2.1, finding 3): the button in the head appears only with briefings.
        Assert.Equal("Briefing erstellen", Assert.Single(page.FindAll(".knopf-haupt")).TextContent);
        Assert.Empty(page.FindAll("[data-testid=neu]"));
        Assert.Empty(page.FindAll("[data-testid=filter]"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task An_interrupted_run_is_shown_as_such()
    {
        var runId = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Running);

        var page = RenderRuns();

        Assert.Equal("unterbrochen", page.Find($"tr[data-run='{runId}'] [data-testid=status]").TextContent);
    }

    [Fact]
    public async Task A_run_started_here_appears_without_reloading_the_page()
    {
        Services(waiting: true);
        var page = Loaded(context.Render<RunsPage>());
        Assert.Contains("Noch keine Briefings.", page.Markup, StringComparison.Ordinal);

        var runId = (await coordinator!.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;

        page.WaitForAssertion(() => Assert.Equal("in Arbeit", page.Find($"tr[data-run='{runId}'] [data-testid=status]").TextContent), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task The_layout_names_the_pages_after_the_glossary_and_keeps_to_the_blocklist()
    {
        Services();
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval);

        context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var layout = context.Render<MainLayout>(parameters => parameters.Add(component => component.Body, (RenderFragment)(builder => builder.AddContent(0, "Inhalt"))));
        layout.WaitForAssertion(() => Assert.Single(layout.FindAll("[data-testid=wartende]")));

        Assert.Equal(["Neues Briefing", "Briefings1 wartet auf dich"], layout.FindAll("nav[aria-label=Hauptnavigation] a").Select(link => link.TextContent.Trim()));
        Assert.Equal("Weibel", layout.Find("header a > span").TextContent);
        Assert.Contains("Nur öffentliche Daten aus dem Parlament und dem Fahrplan", layout.Find("footer").TextContent, StringComparison.Ordinal);
        Assert.Equal("Inhalt", layout.Find("main#inhalt").TextContent.Trim());
        Assert.Empty(Blocklist.Words(layout.Markup));
    }

    [Fact]
    public async Task The_counter_shows_how_many_runs_wait_and_follows_a_run_of_this_process()
    {
        Services();
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved);
        var counter = Loaded(context.Render<WaitingCount>());
        Assert.Empty(counter.FindAll("[data-testid=wartende]"));

        await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval);
        var runId = (await coordinator!.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;
        await RunCoordinatorTests.EndOf(coordinator, runId);

        counter.WaitForAssertion(() => Assert.Equal("2 warten auf dich", counter.Find("[data-testid=wartende]").TextContent), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task One_waiting_run_is_counted_in_the_singular()
    {
        Services();
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval);

        var counter = Loaded(context.Render<WaitingCount>());

        Assert.Equal("1 wartet auf dich", counter.Find("[data-testid=wartende]").TextContent);
    }

    [Fact]
    public async Task Under_the_form_the_last_five_runs_are_shown_with_a_link_to_all()
    {
        Services();
        var ids = new List<string>();
        for (var minutes = 1; minutes <= 7; minutes++)
        {
            ids.Add((await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, $"Thema {minutes}", minutesAgo: minutes)).Value);
        }

        var recent = Loaded(context.Render<RecentRuns>());

        Assert.Equal(ids.Take(5), recent.FindAll("[data-testid=letzte] li").Select(item => item.GetAttribute("data-run")));
        Assert.Equal("Thema 1", recent.Find("[data-testid=letzte] li a span.font-semibold").TextContent);
        // The badge column holds «abgebrochen (Budget)» without touching the subject (task 2.1, finding 9).
        Assert.All(recent.FindAll("[data-testid=letzte] li a > span:first-child"), cell => Assert.Contains("sm:w-44", cell.ClassList));
        Assert.Equal("runs", recent.FindAll("a").Single(link => link.TextContent == "Alle Briefings →").GetAttribute("href"));
        Assert.Empty(Blocklist.Words(recent.Markup));
    }

    [Fact]
    public void Without_runs_the_form_shows_no_list()
    {
        Services();

        Assert.Empty(Loaded(context.Render<RecentRuns>()).Markup.Trim());
    }
}
