using Bunit;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Components.Layout;
using Weibel.Web.Components.Runs;
using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

using RunsPage = Weibel.Web.Components.Pages.Runs;

namespace Weibel.Web.Tests;

/// <summary>Page «Läufe», the last runs under the form and the counter in the navigation (spec 002, task 1.4, AK-4.1, AK-7.4).</summary>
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
    public async Task All_runs_are_listed_newest_first_with_status_appointment_subject_cost_change_and_origin()
    {
        var old = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, "Armeebotschaft", minutesAgo: 60, cost: 0.66m, origin: RunSurface.Web);
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, "Ausbau Bahninfrastruktur", minutesAgo: 1);

        var page = RenderRuns();

        Assert.Equal([waiting.Value, old.Value], Rows(page));
        var first = page.Find($"tr[data-run='{waiting}']");
        Assert.Equal("wartet auf dich", first.QuerySelector("[data-testid=status]")!.TextContent);
        Assert.Equal("08.12.2026 10:00", first.QuerySelector("[data-testid=termin]")!.TextContent);
        Assert.Equal($"runs/{waiting}", first.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Ausbau Bahninfrastruktur", first.QuerySelector("a")!.TextContent);
        Assert.Equal("CLI", first.QuerySelector("[data-testid=herkunft]")!.TextContent);
        var second = page.Find($"tr[data-run='{old}']");
        Assert.Equal("0.66 USD (geschätzt)", second.QuerySelector("[data-testid=kosten]")!.TextContent);
        Assert.Equal("03.12.2026 08:01", second.QuerySelector("[data-testid=geaendert]")!.TextContent);
        Assert.Equal("Browser", second.QuerySelector("[data-testid=herkunft]")!.TextContent);
        Assert.Equal("2 Läufe", page.Find("[data-testid=anzahl]").TextContent);
    }

    [Fact]
    public async Task Waiting_runs_are_highlighted_and_not_by_colour_alone()
    {
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, minutesAgo: 1);
        var approved = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 2);

        var page = RenderRuns();

        Assert.Equal("true", page.Find($"tr[data-run='{waiting}']").GetAttribute("data-waiting"));
        Assert.Contains("border-l-sky-800", page.Find($"tr[data-run='{waiting}']").ClassName, StringComparison.Ordinal);
        Assert.Null(page.Find($"tr[data-run='{approved}']").GetAttribute("data-waiting"));
        Assert.Contains("bg-warn-soft", page.Find($"tr[data-run='{waiting}'] [data-testid=status]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_cards_for_small_screens_show_the_same_runs()
    {
        var first = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Rejected, minutesAgo: 1);
        var second = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 2);

        var page = RenderRuns();

        Assert.Equal([first.Value, second.Value], page.FindAll("[data-testid=karten] li").Select(card => card.GetAttribute("data-run")));
        Assert.Contains("sm:hidden", page.Find("[data-testid=karten]").ClassName, StringComparison.Ordinal);
        Assert.Contains("hidden", page.Find("table").ClassList);
        Assert.Contains("sm:table", page.Find("table").ClassList);
    }

    [Fact]
    public async Task The_filter_comes_from_the_address()
    {
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, minutesAgo: 1);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 2);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, minutesAgo: 3);

        var page = RenderRuns("runs?status=wartet");

        Assert.Equal([waiting.Value], Rows(page));
        Assert.Equal("wartet", page.Find("#filter").GetAttribute("value"));
        Assert.Equal("1 von 3 Läufen", page.Find("[data-testid=anzahl]").TextContent);
        Assert.Equal(
            ["Alle (3)", "in Arbeit (0)", "wartet auf dich (1)", "freigegeben (1)", "abgelehnt (0)", "abgebrochen (0)", "Fehler (1)", "unterbrochen (0)"],
            page.FindAll("#filter option").Select(option => option.TextContent));
    }

    [Fact]
    public async Task Choosing_a_status_filters_the_list_and_puts_the_filter_into_the_address()
    {
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, minutesAgo: 1);
        var approved = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 2);
        var page = RenderRuns();

        await page.InvokeAsync(() => page.Find("#filter").ChangeAsync(new ChangeEventArgs { Value = "freigegeben" }));

        Assert.Equal([approved.Value], Rows(page));
        Assert.EndsWith("runs?status=freigegeben", context.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_filter_without_runs_says_so_and_links_to_all_runs()
    {
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved);

        var page = RenderRuns("runs?status=abgelehnt");

        Assert.Equal("Keine Läufe mit Status «abgelehnt». Alle Läufe zeigen", page.Find("[data-testid=leer]").TextContent);
        Assert.Equal("runs", page.Find("[data-testid=leer] a").GetAttribute("href"));
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public void Without_runs_the_page_says_how_to_start()
    {
        var page = RenderRuns();

        Assert.Equal("Noch keine Läufe. Starte den ersten Lauf.", page.Find("h1 + p").TextContent);
        Assert.Equal("", page.Find("h1 + p a").GetAttribute("href"));
        Assert.Empty(page.FindAll("#filter"));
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
        Assert.Contains("Noch keine Läufe.", page.Markup, StringComparison.Ordinal);

        var runId = (await coordinator!.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;

        page.WaitForAssertion(() => Assert.Equal("in Arbeit", page.Find($"tr[data-run='{runId}'] [data-testid=status]").TextContent), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task The_layout_names_the_pages_after_the_glossary_and_keeps_to_the_blocklist()
    {
        Services();
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval);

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
