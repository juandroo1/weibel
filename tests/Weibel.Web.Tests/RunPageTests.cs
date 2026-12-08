using AngleSharp.Dom;

using Bunit;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Agents.Review;
using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Components.Pages;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Page «Lauf» (spec 002, tasks 1.2 and 1.3, AK-2.1 to AK-2.5, AK-3.1 to AK-3.7) with fake models and the mocks, without cost.</summary>
public sealed class RunPageTests : IAsyncDisposable
{
    private const string Trace = "4bf92f3577b34da6a3ce929d0e0e4736";

    private readonly RunFixture fixture = new();
    private readonly BunitContext context = new();
    private readonly GateChatClient gate = new(RunFixture.Author());
    private readonly RunCoordinator coordinator;

    public RunPageTests()
    {
        coordinator = RunCoordinatorTests.Coordinator(fixture, RunCoordinatorTests.Waiting(gate));
        context.Services.AddSingleton(coordinator);
        context.Services.AddSingleton(fixture.Store);
        context.Services.AddSingleton(new RunOverview(fixture.Store, coordinator));
        context.Services.AddSingleton(WebSettings.Load(TestConfiguration.From(fixture.Variables()), inContainer: false));
        context.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(RunFixture.Now));
        context.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        gate.Open();
        await coordinator.StopAsync(CancellationToken.None);
        coordinator.Dispose();
        await fixture.DisposeAsync();
    }

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    /// <summary>The page once run.json and, for a waiting run, its version are read.</summary>
    private IRenderedComponent<Run> Render(string id)
    {
        var page = context.Render<Run>(parameters => parameters.Add(page => page.Id, id));
        page.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("Lade Lauf", page.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain("Lade Fassung", page.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain("Lade Ergebnis", page.Markup, StringComparison.Ordinal);
        });
        return page;
    }

    private static string Text(IRenderedComponent<Run> page, string selector) => page.Find(selector).TextContent.Trim();

    private static Task Click(IRenderedComponent<Run> page, string label) =>
        page.InvokeAsync(() => page.FindAll("button").Single(button => button.TextContent.Trim() == label).ClickAsync(new MouseEventArgs()));

    private async Task<RunId> SaveAsync(RunStatus status, string? message = null, params string[] traces)
    {
        var runId = RunId.New(TimeProvider.System);
        var created = RunFixture.Now.AddMinutes(-3);
        await fixture.Store.SaveAsync(new RunRecord(
            runId.Value, status, "Ausbau Bahninfrastruktur", RunFixture.Request.Appointment, "de", created, created.AddSeconds(95),
            new BudgetUsage(7, 12000, 900, 0.42m, true), 0, traces, message), Token);
        return runId;
    }

    [Fact]
    public async Task An_active_run_shows_its_steps_and_counters_and_can_be_cancelled_after_a_question()
    {
        var runId = (await coordinator.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;
        await RunCoordinatorTests.UntilAuthorStarted(coordinator, runId);

        var page = Render(runId.Value);

        page.WaitForAssertion(() => Assert.Contains("läuft", Text(page, "[data-step=Author]"), StringComparison.Ordinal));
        Assert.Contains("(Entwurf)", Text(page, "[data-step=Author]"), StringComparison.Ordinal);
        Assert.EndsWith("fertig", Text(page, "[data-step=Research]"), StringComparison.Ordinal);
        Assert.EndsWith("fertig", Text(page, "[data-step=Travel]"), StringComparison.Ordinal);
        Assert.EndsWith("wartet", Text(page, "[data-step=Output]"), StringComparison.Ordinal);
        Assert.Equal("läuft", Text(page, "[data-testid=status]"));
        Assert.Matches(@"^\d+ von 40$", Text(page, "[data-testid=aufrufe]"));
        Assert.Equal("Status: läuft, Autor", Text(page, "[role=status]"));
        Assert.Contains("Du kannst die Seite verlassen", Text(page, "[data-testid=warten]"), StringComparison.Ordinal);

        await Click(page, "Lauf abbrechen");
        Assert.Equal("Lauf wirklich abbrechen?", Text(page, "[role=alertdialog] #abbrechen-frage"));
        await Click(page, "Weiterlaufen lassen");
        Assert.Empty(page.FindAll("[role=alertdialog]"));
        Assert.True(coordinator.Get(runId)!.IsActive);

        await Click(page, "Lauf abbrechen");
        await Click(page, "Ja, abbrechen");

        page.WaitForAssertion(() => Assert.Equal("abgebrochen", Text(page, "[data-testid=status]")), TimeSpan.FromSeconds(20));
        Assert.Contains("Der Lauf wurde abgebrochen.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.EndsWith("abgebrochen", Text(page, "[data-step=Author]"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public async Task A_failed_run_shows_its_message_in_plain_text_and_the_trace()
    {
        var runId = await SaveAsync(RunStatus.Failed, "Claude-Code-CLI nicht gefunden.", Trace);

        var page = Render(runId.Value);

        Assert.Equal("Fehler", Text(page, "[data-testid=status]"));
        Assert.Contains("Der Lauf ist mit einem Fehler beendet.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains("Claude-Code-CLI nicht gefunden.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        var link = page.FindAll("a").Single(anchor => anchor.TextContent == "Trace im Aspire Dashboard");
        Assert.Equal($"http://127.0.0.1:18888/traces/detail/{Trace}", link.GetAttribute("href"));
        Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
        Assert.Equal("0.42 USD (geschätzt)", Text(page, "[data-testid=kosten]"));
        Assert.Equal("7 von 40", Text(page, "[data-testid=aufrufe]"));
        Assert.Equal("1:35", Text(page, "[data-testid=zeit]"));
        Assert.Empty(page.FindAll("[data-step]"));
        Assert.Empty(page.FindAll("[data-testid=warten]"));
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public async Task A_run_that_no_longer_works_shows_the_machine_time_of_the_whole_run()
    {
        // Usability task 2.2, B3: after an approval the head said 0:00, the result 1:55.
        var runId = await SaveAsync(RunStatus.Failed, "Abgebrochen.");
        var record = (await fixture.Store.LoadAsync(runId, Token))!;
        await fixture.Store.SaveAsync(record with { ActiveSeconds = 115.4 }, Token);

        var page = Render(runId.Value);

        Assert.Equal("Dauer", page.Find("[data-testid=zeit]").PreviousElementSibling!.TextContent);
        Assert.Equal("1:55", Text(page, "[data-testid=zeit]"));
    }

    [Fact]
    public async Task A_run_over_budget_says_so()
    {
        var runId = await SaveAsync(RunStatus.BudgetExceeded, "Budget erreicht: 40 von 40 LLM-Aufrufen.");

        var page = Render(runId.Value);

        Assert.Contains("Budget erreicht", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains("Einen Trace gibt es zu diesem Lauf nicht.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_run_of_the_cli_shows_that_it_runs_there()
    {
        var runId = await SaveAsync(RunStatus.Running);
        using var cliLock = fixture.Store.TryLock(runId);

        var page = Render(runId.Value);

        Assert.Equal("läuft", Text(page, "[data-testid=status]"));
        Assert.Contains("Der Lauf läuft im CLI.", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public async Task A_waiting_run_without_a_saved_version_points_to_the_terminal()
    {
        var runId = await SaveAsync(RunStatus.AwaitingApproval);

        var page = Render(runId.Value);

        Assert.Equal("wartet auf Freigabe", Text(page, "[data-testid=status]"));
        Assert.Contains($"weibel resume {runId}", page.Markup, StringComparison.Ordinal);
    }

    /// <summary>A run of the coordinator that waits for approval; its saved version gets the defects to show.</summary>
    private async Task<RunId> WaitingRunAsync(int openIssues = 0, int removed = 0, string? markdown = null)
    {
        gate.Open();
        var runId = (await coordinator.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;
        Assert.Equal(RunStatus.AwaitingApproval, (await RunCoordinatorTests.EndOf(coordinator, runId)).Result!.Status);
        var approval = (await fixture.Store.LoadApprovalAsync(runId, Token))!;
        var issues = Enumerable.Range(1, openIssues)
            .Select(n => new ReviewIssue($"S{n}", n == 1 ? RunFixture.Sentence : $"Satz {n}, den es nicht gibt.", $"Problem {n}", ReviewSeverity.Major))
            .ToList();
        await fixture.Store.SaveApprovalAsync(
            runId, approval with { Markdown = markdown ?? approval.Markdown, OpenReviewIssues = issues, RemovedSentences = removed }, Token);
        return runId;
    }

    private static Task Type(IRenderedComponent<Run> page, string selector, string value) =>
        page.InvokeAsync(() => page.Find(selector).InputAsync(new ChangeEventArgs { Value = value }));

    private static bool HasButton(IRenderedComponent<Run> page, string label) => page.FindAll("button").Any(button => button.TextContent.Trim() == label);

    [Fact]
    public async Task A_waiting_run_shows_the_briefing_with_a_notice_and_its_marked_defects()
    {
        var runId = await WaitingRunAsync(openIssues: 2, removed: 1);

        var page = Render(runId.Value);

        Assert.Equal("wartet auf Freigabe", Text(page, "[data-testid=status]"));
        Assert.Equal("Ablehnungen bisher: 0 von höchstens 3", Text(page, "[data-testid=ablehnungen]"));
        Assert.StartsWith(
            "Bitte genau prüfen: 2 offene Mängel des Prüf-Agents, 1 Satz ohne Beleg entfernt.", Text(page, "[data-testid=hinweis]"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=geprueft]"));
        Assert.Empty(page.FindAll("[data-testid=letzter-kommentar]"));
        Assert.Contains("– Satz im Text nicht gefunden", Text(page, "[data-testid=hinweis]"), StringComparison.Ordinal);
        Assert.StartsWith("Briefing:", Text(page, "article h1"), StringComparison.Ordinal);
        var mark = page.Find("article mark");
        Assert.Equal(RunFixture.Sentence.TrimEnd('.') + " [1].", mark.TextContent);
        Assert.Equal("Mangel (schwer): Problem 1", page.Find($"#{mark.GetAttribute("aria-describedby")}").TextContent);
        Assert.All(page.FindAll("article a[target]"), link => Assert.Equal("noopener noreferrer", link.GetAttribute("rel")));
        Assert.True(HasButton(page, "Freigeben") && HasButton(page, "Ablehnen mit Kommentar") && HasButton(page, "Später entscheiden"));
    }

    [Fact]
    public async Task Approving_with_open_defects_asks_first_and_then_writes_the_output()
    {
        var runId = await WaitingRunAsync(openIssues: 1);
        var page = Render(runId.Value);

        await Click(page, "Freigeben");
        Assert.Equal("Trotz 1 offenen Mangels freigeben?", Text(page, "[role=alertdialog] #freigeben-frage"));
        await Click(page, "Zurück");
        Assert.Empty(page.FindAll("[role=alertdialog]"));
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(runId, Token))!.Status);

        await Click(page, "Freigeben");
        await Click(page, "Ja, freigeben");

        page.WaitForAssertion(() => Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind geschrieben.", Text(page, "[data-testid=ergebnis]")), TimeSpan.FromSeconds(20));
        Assert.Empty(page.FindAll("[data-step=Research]"));
        Assert.EndsWith("fertig", Text(page, "[data-step=Output]"), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile)));
    }

    [Fact]
    public async Task A_run_of_the_cli_approved_in_the_browser_shows_its_progress_and_result()
    {
        var runId = await RunCoordinatorDecisionTests.WaitingCliRunAsync(fixture);
        var page = Render(runId.Value);
        Assert.Null(coordinator.Get(runId));

        await Click(page, "Freigeben");

        page.WaitForAssertion(() => Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind geschrieben.", Text(page, "[data-testid=ergebnis]")), TimeSpan.FromSeconds(20));
        Assert.EndsWith("fertig", Text(page, "[data-step=Output]"), StringComparison.Ordinal);
        Assert.Equal(["Approval", "Output"], page.FindAll("[data-step]").Select(step => step.GetAttribute("data-step")));
        Assert.Equal("freigegeben", Text(page, "[data-testid=status]"));
    }

    [Fact]
    public async Task Approving_without_open_defects_needs_no_question()
    {
        var runId = await WaitingRunAsync();
        var page = Render(runId.Value);
        Assert.Empty(page.FindAll("[data-testid=hinweis]"));
        Assert.StartsWith("Geprüft: Faktencheck bestanden, keine offenen Mängel.", Text(page, "[data-testid=geprueft]"), StringComparison.Ordinal);

        await Click(page, "Freigeben");

        page.WaitForAssertion(() => Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind geschrieben.", Text(page, "[data-testid=ergebnis]")), TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task A_rejection_needs_a_comment_then_shows_the_progress_and_the_new_version()
    {
        var runId = await WaitingRunAsync(openIssues: 1);
        var page = Render(runId.Value);

        await Click(page, "Ablehnen mit Kommentar");
        await Click(page, "Ablehnung senden");
        Assert.Equal("Bitte schreibe einen Kommentar: Was soll der Autor ändern?", Text(page, "#kommentar-fehler"));
        Assert.Equal("true", page.Find("#kommentar").GetAttribute("aria-invalid"));
        Assert.Contains("kommentar-fehler", page.Find("#kommentar").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(runId, Token))!.Status);

        await Type(page, "#kommentar", "Bitte die Position des Bundesrats ergänzen.");
        await Click(page, "Ablehnung senden");

        page.WaitForAssertion(() => Assert.Equal("Ablehnungen bisher: 1 von höchstens 3", Text(page, "[data-testid=ablehnungen]")), TimeSpan.FromSeconds(20));
        Assert.Contains("nach Ablehnung 1", Text(page, "[data-step=Author]"), StringComparison.Ordinal);
        Assert.Equal("wartet auf Freigabe", Text(page, "[data-testid=status]"));

        // Usability task 2.2, B2: the new version shows the comment it answers.
        page.WaitForAssertion(() => Assert.StartsWith(
            "Kommentar zur Ablehnung 1 «Bitte die Position des Bundesrats ergänzen.»",
            string.Join(' ', page.Find("[data-testid=letzter-kommentar]").Children.Select(child => child.TextContent.Trim())),
            StringComparison.Ordinal));
        Assert.Equal(1, (await fixture.Store.LoadAsync(runId, Token))!.Rejections);
    }

    [Fact]
    public async Task Deciding_later_leads_to_the_runs_and_leaves_the_run_waiting()
    {
        var runId = await WaitingRunAsync();
        var page = Render(runId.Value);

        await Click(page, "Später entscheiden");

        Assert.EndsWith("/runs", context.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(runId, Token))!.Status);
    }

    [Fact]
    public async Task A_run_the_terminal_holds_is_shown_without_choices()
    {
        var runId = await WaitingRunAsync();
        using var cliLock = fixture.Store.TryLock(runId);

        var page = Render(runId.Value);

        Assert.Contains("wartet im Terminal auf eine Entscheidung", Text(page, "[data-testid=gesperrt]"), StringComparison.Ordinal);
        Assert.False(HasButton(page, "Freigeben"));
        Assert.NotEmpty(page.FindAll("article h1"));
    }

    [Fact]
    public async Task Content_of_the_briefing_never_runs_as_markup()
    {
        var markdown = await File.ReadAllTextAsync(Path.Combine(MockServer.FixturesDirectory, "web", "injection-briefing.md"), Token);
        var runId = await WaitingRunAsync(markdown: markdown);

        var page = Render(runId.Value);

        var article = page.Find("article");
        Assert.Empty(article.QuerySelectorAll("script, img, iframe"));
        Assert.Contains("<script>alert('skript')</script>", article.TextContent, StringComparison.Ordinal);
        Assert.All(article.QuerySelectorAll("a"), link => Assert.Matches("^(https://|#quelle-)", link.GetAttribute("href")!));
        Assert.DoesNotContain("<script", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_approved_run_shows_its_summary_downloads_and_briefing()
    {
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);

        var page = Render(runId.Value);

        Assert.Equal("freigegeben", Text(page, "[data-testid=status]"));
        Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind geschrieben.", Text(page, "[data-testid=ergebnis]"));
        Assert.Equal("0", Text(page, "[data-testid=revisionen]"));
        Assert.Equal("0", Text(page, "[data-testid=ablehnungen]"));
        Assert.Equal("CLI", Text(page, "[data-testid=gestartet]"));
        Assert.EndsWith("im CLI", Text(page, "[data-testid=freigegeben]"), StringComparison.Ordinal);
        Assert.Matches(@"^\d+\.\d{2} USD", Text(page, "[data-testid=kosten-bericht]"));
        Assert.Matches(@"^\d+:\d{2}$", Text(page, "[data-testid=dauer]"));

        var downloads = page.FindAll("[data-testid=downloads] a");
        Assert.Equal(
            [$"runs/{runId}/files/briefing.md", $"runs/{runId}/files/anreise.ics", $"runs/{runId}/files/run-report.json"],
            downloads.Select(link => link.GetAttribute("href")));
        Assert.Equal(["briefing.md", "anreise.ics", "run-report.json"], downloads.Select(link => link.GetAttribute("download")));
        Assert.Equal("Briefing (briefing.md)", downloads[0].TextContent);
        Assert.Empty(page.FindAll("[data-testid=fehlend]"));
        Assert.StartsWith("Öffne die Kalenderdatei nach dem Herunterladen", Text(page, "[data-testid=kalender-hinweis]"), StringComparison.Ordinal);

        var article = page.Find("article[aria-label='Freigegebenes Briefing']");
        Assert.Contains("stolzes Eisenbahnland", article.TextContent, StringComparison.Ordinal);
        Assert.Empty(article.QuerySelectorAll("mark"));
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public async Task An_approved_run_without_its_report_shows_what_is_there()
    {
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        File.Delete(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.ReportFile));

        var page = Render(runId.Value);

        Assert.Contains("keine Zusammenfassung", Text(page, "[data-testid=ohne-bericht]"), StringComparison.Ordinal);
        Assert.Equal(["briefing.md", "anreise.ics"], page.FindAll("[data-testid=downloads] a").Select(link => link.GetAttribute("download")));
        Assert.StartsWith("Nicht im Datenordner: run-report.json.", Text(page, "[data-testid=fehlend]"), StringComparison.Ordinal);
        Assert.NotEmpty(page.FindAll("article"));
    }

    [Fact]
    public async Task A_run_with_several_traces_links_each_of_them()
    {
        const string resumed = "0af7651916cd43dd8448eb211c80319c";
        var runId = await SaveAsync(RunStatus.Rejected, null, Trace, resumed);

        var page = Render(runId.Value);

        var links = page.FindAll("[data-testid=traces] a");
        Assert.Equal(["Start", "Fortsetzung 1"], links.Select(link => link.TextContent));
        Assert.Equal(
            [$"http://127.0.0.1:18888/traces/detail/{Trace}", $"http://127.0.0.1:18888/traces/detail/{resumed}"],
            links.Select(link => link.GetAttribute("href")));
        Assert.All(links, link => Assert.Equal("_blank", link.GetAttribute("target")));
        Assert.StartsWith("Traces im Aspire Dashboard:", Text(page, "[data-testid=traces]"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_interrupted_run_says_so_and_offers_a_new_run()
    {
        var runId = await SaveAsync(RunStatus.Running);

        var page = Render(runId.Value);

        Assert.Equal("unterbrochen", Text(page, "[data-testid=status]"));
        Assert.StartsWith("Der Lauf wurde unterbrochen.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains("Starte einen neuen Lauf.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.DoesNotContain("läuft im CLI", page.Markup, StringComparison.Ordinal);
        Assert.Equal("1:35", Text(page, "[data-testid=zeit]"));
        Assert.Empty(page.FindAll("button"));
    }

    [Theory]
    [InlineData("nicht-da")]
    [InlineData("..%2Frun.json")]
    [InlineData("20261203-090000-abcd")]
    public void An_unknown_run_is_not_found_with_a_way_on(string id)
    {
        var page = Render(id);

        Assert.Equal("Briefing nicht gefunden", Text(page, "h1"));
        Assert.Contains("Starte einen neuen Lauf.", page.Markup, StringComparison.Ordinal);
    }
}
