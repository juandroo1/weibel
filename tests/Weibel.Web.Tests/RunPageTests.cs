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
using Weibel.Web.Components.Runs;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>
/// Page of a briefing (spec 002, tasks 1.2 and 1.3, AK-2.1 to AK-2.5, AK-3.1 to AK-3.7; spec 003, task 1.2, AK-4.1, AK-4.2,
/// AK-5.1, AK-5.2) with fake models and the mocks, without cost.
/// </summary>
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
        context.Services.AddSingleton(WebSettings.Load(TestConfiguration.From(fixture.Variables((WebAuth.Variable, "local"))), inContainer: false));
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
            Assert.DoesNotContain("Lade Briefing", page.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain("Lade Fassung", page.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain("Lade Ergebnis", page.Markup, StringComparison.Ordinal);
        });
        return page;
    }

    private static string Text(IRenderedComponent<Run> page, string selector) => page.Find(selector).TextContent.Trim();

    /// <summary>Clicks the first button with this label: «Deine Entscheidung» comes before the bar for phones.</summary>
    private static Task Click(IRenderedComponent<Run> page, string label) =>
        page.InvokeAsync(() => page.FindAll("button").First(button => button.TextContent.Trim() == label).ClickAsync(new MouseEventArgs()));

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
    public async Task An_active_briefing_shows_its_course_in_plain_words_and_can_be_cancelled_after_a_question()
    {
        var runId = (await coordinator.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;
        await RunCoordinatorTests.UntilAuthorStarted(coordinator, runId);

        var page = Render(runId.Value);

        page.WaitForAssertion(() => Assert.Equal("active", page.Find("[data-step=Author]").GetAttribute("data-step-state")));
        Assert.Equal("step", page.Find("[data-step=Author]").GetAttribute("aria-current"));
        Assert.Equal("Briefing schreiben: in ArbeitEntwurf", Text(page, "[data-step=Author]"));

        // AK-4.1: research and journey are one stage, at the same time; the rest follows one after the other.
        var stages = page.FindAll("[data-stepper] > li");
        Assert.Equal(7, stages.Count);
        Assert.Equal(["Research", "Travel"], stages[0].QuerySelectorAll("[data-step]").Select(step => step.GetAttribute("data-step")));
        Assert.Contains("Gleichzeitig:", stages[0].TextContent, StringComparison.Ordinal);
        Assert.Equal(
            ["Parlament durchsuchen", "Anreise planen", "Briefing schreiben", "Belege prüfen", "Inhalt prüfen", "Unbelegtes entfernen", "Deine Freigabe", "Dateien erstellen"],
            page.FindAll("[data-step] > p:first-child").Select(name => name.FirstChild!.TextContent));
        Assert.Equal("done", page.Find("[data-step=Research]").GetAttribute("data-step-state"));
        Assert.Equal("done", page.Find("[data-step=Travel]").GetAttribute("data-step-state"));
        Assert.Equal("pending", page.Find("[data-step=Output]").GetAttribute("data-step-state"));

        // The workflow reports the fact check around the author; the page shows one step in progress at a time.
        Assert.Equal("pending", page.Find("[data-step=FactCheck]").GetAttribute("data-step-state"));
        Assert.Single(page.FindAll("[data-step-state=active]"));

        // AK-4.2: status, appointment and time stay visible; counts and IDs only under «Technische Angaben», closed.
        Assert.Equal("in Arbeit", Text(page, "[data-testid=status]"));
        Assert.Equal(SwissTime.Format(RunFixture.Request.Appointment), Text(page, "[data-testid=termin]"));
        Assert.Equal("Seit", page.Find("[data-testid=zeit]").PreviousElementSibling!.TextContent);
        var technical = page.Find("[data-testid=technisch]");
        Assert.False(technical.HasAttribute("open"));
        Assert.Matches(@"^\d+ von höchstens 40$", technical.QuerySelector("[data-testid=aufrufe]")!.TextContent);
        Assert.Equal(runId.Value, technical.QuerySelector("[data-testid=lauf-id]")!.TextContent);
        Assert.Equal("Status: in Arbeit, Briefing schreiben", Text(page, "[role=status]"));
        Assert.Equal(RunPageText.Waiting, Text(page, "[data-testid=warten]"));
        Assert.Empty(Blocklist.Words(page.Markup));

        await Click(page, "Abbrechen");
        Assert.Equal("Briefing wirklich abbrechen?", Text(page, "[role=alertdialog] #abbrechen-frage"));
        Assert.Empty(Blocklist.Words(page.Markup));
        await Click(page, "Weiterlaufen lassen");
        Assert.Empty(page.FindAll("[role=alertdialog]"));
        Assert.True(coordinator.Get(runId)!.IsActive);

        await Click(page, "Abbrechen");
        await Click(page, "Ja, abbrechen");

        page.WaitForAssertion(() => Assert.Equal("abgebrochen", Text(page, "[data-testid=status]")), TimeSpan.FromSeconds(20));
        Assert.StartsWith(RunPageText.CancelledTitle, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains(RunPageText.CancelledText, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        // Stopped by the person, not failed: grey, no red cross (task 2.1, finding 7).
        Assert.Equal("stopped", page.Find("[data-step=Author]").GetAttribute("data-step-state"));
        Assert.Empty(page.FindAll(".bg-error"));
        Assert.Equal("pending", page.Find("[data-step=FactCheck]").GetAttribute("data-step-state"));
        Assert.Contains(": abgebrochen", Text(page, "[data-step=Author]"), StringComparison.Ordinal);
        Assert.Equal("Dauer", page.Find("[data-testid=zeit]").PreviousElementSibling!.TextContent);
        Assert.Empty(page.FindAll("button"));
        Assert.Empty(page.FindAll("[data-testid=warten]"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_failed_briefing_says_what_happened_in_plain_words_and_keeps_the_technical_message()
    {
        var runId = await SaveAsync(RunStatus.Failed, "Claude-Code-CLI nicht gefunden.", Trace);

        var page = Render(runId.Value);

        Assert.Equal("Fehler", Text(page, "[data-testid=status]"));
        var notice = page.Find("[data-testid=meldung]");
        Assert.Equal("error", notice.GetAttribute("data-notice"));
        Assert.StartsWith(RunPageText.FailedTitle, notice.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains(RunPageText.FailedText, notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("", notice.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Neues Briefing", notice.QuerySelector("a")!.TextContent);
        Assert.DoesNotContain("Claude-Code-CLI", notice.TextContent, StringComparison.Ordinal);

        Assert.Equal("Claude-Code-CLI nicht gefunden.", Text(page, "details[data-technisch] [data-testid=technische-meldung]"));
        var link = page.Find("[data-testid=traces] a");
        Assert.Equal("öffnen", link.TextContent);
        Assert.Equal($"http://127.0.0.1:18888/traces/detail/{Trace}", link.GetAttribute("href"));
        Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
        Assert.Equal("0.42 USD (geschätzt)", Text(page, "[data-testid=kosten]"));
        Assert.Equal("7 von höchstens 40", Text(page, "[data-testid=aufrufe]"));
        Assert.Equal("1:35", Text(page, "[data-testid=zeit]"));
        Assert.Empty(page.FindAll("[data-step]"));
        Assert.Empty(page.FindAll("[data-testid=warten]"));
        Assert.Empty(page.FindAll("button"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Theory]
    [InlineData(Weibel.Core.Llm.LlmFailure.InvalidKey, "«Konto»")]
    [InlineData(Weibel.Core.Llm.LlmFailure.NoPermission, "anderes Modell")]
    [InlineData(Weibel.Core.Llm.LlmFailure.NoCredit, "Anthropic Console auf")]
    [InlineData(Weibel.Core.Llm.LlmFailure.RateLimited, "einige Minuten")]
    [InlineData(Weibel.Core.Llm.LlmFailure.Overloaded, "später")]
    public async Task An_error_of_anthropic_says_what_happened_and_the_next_step(Weibel.Core.Llm.LlmFailure failure, string nextStep)
    {
        const string Original = "401 Unauthorized: invalid x-api-key sk-ant-***";
        var runId = await SaveAsync(RunStatus.Failed, Original, Trace);
        var record = (await fixture.Store.LoadAsync(runId, Token))!;
        await fixture.Store.SaveAsync(record with { LlmFailure = failure }, Token);

        var page = Render(runId.Value);

        var notice = page.Find("[data-testid=meldung]");
        Assert.Equal("error", notice.GetAttribute("data-notice"));
        Assert.StartsWith(RunPageText.Anthropic(failure).Title, notice.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains(RunPageText.Anthropic(failure).Text, notice.TextContent, StringComparison.Ordinal);
        Assert.Contains(nextStep, notice.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("x-api-key", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal(Original, Text(page, "details[data-technisch] [data-testid=technische-meldung]"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_briefing_cancelled_by_a_locked_account_says_so()
    {
        var runId = await SaveAsync(RunStatus.Cancelled, RunCoordinator.LockedMessage);

        var page = Render(runId.Value);

        Assert.StartsWith(RunPageText.LockedTitle, page.Find("[data-testid=meldung]").TextContent.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_briefing_that_no_longer_works_shows_the_machine_time_of_the_whole_run()
    {
        // Usability task 2.2 of spec 002, B3: after an approval the head said 0:00, the result 1:55.
        var runId = await SaveAsync(RunStatus.Failed, "Abgebrochen.");
        var record = (await fixture.Store.LoadAsync(runId, Token))!;
        await fixture.Store.SaveAsync(record with { ActiveSeconds = 115.6 }, Token);

        var page = Render(runId.Value);

        Assert.Equal("Dauer", page.Find("[data-testid=zeit]").PreviousElementSibling!.TextContent);
        // Rounded as in the summary of the result (usability task 2.2 of spec 003, U4: 2:34 above, 2:35 below).
        Assert.Equal("1:56", Text(page, "[data-testid=zeit]"));
        Assert.Equal(RunResultView.Duration(115.6), Text(page, "[data-testid=zeit]"));
    }

    [Fact]
    public async Task A_briefing_over_budget_says_so_in_plain_words_and_how_to_try_again()
    {
        var runId = await SaveAsync(RunStatus.BudgetExceeded, "Budget erreicht: 40 von 40 LLM-Aufrufen.");

        var page = Render(runId.Value);

        Assert.StartsWith(RunPageText.BudgetTitle, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains(RunPageText.BudgetText, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Equal("warning", page.Find("[data-testid=meldung]").GetAttribute("data-notice"));
        Assert.Equal("Budget erreicht: 40 von 40 LLM-Aufrufen.", Text(page, "[data-testid=technische-meldung]"));
        Assert.Equal("Zu diesem Lauf gibt es keinen Trace.", Text(page, "[data-testid=traces]"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_briefing_stopped_with_the_web_ui_says_so()
    {
        var runId = await SaveAsync(RunStatus.Cancelled, RunCoordinator.ShutdownMessage);

        var page = Render(runId.Value);

        Assert.StartsWith(RunPageText.ShutdownTitle, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_briefing_rejected_as_often_as_allowed_says_so()
    {
        var runId = await SaveAsync(RunStatus.Rejected);

        var page = Render(runId.Value);

        Assert.StartsWith("Kein Briefing: Du hast es dreimal abgelehnt.", Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains(RunPageText.RejectedText, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_briefing_of_the_terminal_shows_that_it_works_there()
    {
        var runId = await SaveAsync(RunStatus.Running);
        using var cliLock = fixture.Store.TryLock(runId);

        var page = Render(runId.Value);

        Assert.Equal("in Arbeit", Text(page, "[data-testid=status]"));
        Assert.Equal(RunPageText.InTerminal, Text(page, "[data-testid=terminal]"));
        Assert.Equal("Seit", page.Find("[data-testid=zeit]").PreviousElementSibling!.TextContent);
        Assert.Empty(page.FindAll("button"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_waiting_run_without_a_saved_version_points_to_the_terminal()
    {
        var runId = await SaveAsync(RunStatus.AwaitingApproval);

        var page = Render(runId.Value);

        Assert.Equal("wartet auf dich", Text(page, "[data-testid=status]"));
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

        Assert.Equal("wartet auf dich", Text(page, "[data-testid=status]"));
        Assert.Equal("Abgelehnt: 0 von 3 Mal. Mit einem Kommentar schreibt Weibel das Briefing neu.", Text(page, "[data-testid=ablehnungen]"));
        var notice = page.Find("[data-testid=hinweis]");
        Assert.Equal("Bitte lies das Briefing und entscheide.", notice.QuerySelector("h2")!.TextContent);
        Assert.Equal(
            ["2 Mängel sind offen; die Sätze sind im Text markiert.", "1 Satz wurde entfernt, weil Weibel ihn nicht prüfen konnte. Welcher und warum, steht im Prüfvermerk (aufgeklappt)."],
            notice.QuerySelectorAll(":scope > p").Select(p => p.TextContent.Trim()));
        var issues = page.FindAll("[data-testid=maengel] li");
        Assert.Equal(2, issues.Count);
        Assert.StartsWith("schwer", issues[0].TextContent.Trim(), StringComparison.Ordinal);
        Assert.DoesNotContain("Satz im Text nicht gefunden", issues[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Satz im Text nicht gefunden", issues[1].TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=geprueft]"));
        Assert.Empty(page.FindAll("[data-testid=letzter-kommentar]"));

        // The reading view (spec 003, AK-2.5): the progress steps give way; the subject stands in the head of the page.
        Assert.Empty(page.FindAll("[data-step]"));
        Assert.Empty(page.FindAll("article h1"));
        Assert.Equal("1 markierter Satz", Text(page, "article [data-testid=markiert]"));
        var mark = page.Find("article mark");
        Assert.Equal(RunFixture.Sentence.TrimEnd('.') + " [1].", mark.TextContent);
        Assert.Equal("Mangel (schwer): Problem 1", page.Find($"#{mark.GetAttribute("aria-describedby")}").TextContent);
        Assert.True(mark.Closest("details")!.HasAttribute("open"));
        Assert.All(page.FindAll("article a[target]"), link => Assert.Equal("noopener noreferrer", link.GetAttribute("rel")));

        // The decision in its column, and the same two actions in the bar for phones.
        Assert.True(HasButton(page, "Freigeben") && HasButton(page, "Ablehnen mit Kommentar") && HasButton(page, "Später entscheiden"));
        var bar = page.Find("[data-testid=aktionsleiste]");
        Assert.Equal(["Freigeben", "Ablehnen"], bar.QuerySelectorAll("button").Select(button => button.TextContent.Trim()));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task The_sections_of_the_briefing_are_closed_except_the_first_and_the_marked_ones()
    {
        var runId = await WaitingRunAsync(markdown: SectionedBriefing);

        var page = Render(runId.Value);

        var sections = page.FindAll("article details[data-abschnitt]");
        Assert.Equal(["Worum geht es", "Positionen", "Anreise", "Quellen"], sections.Select(section => section.QuerySelector("summary h2 > span")!.TextContent.Trim()));
        Assert.Equal([true, false, false, false], sections.Select(section => section.HasAttribute("open")));
        Assert.Equal("4 Abschnitte", Text(page, "[data-testid=abschnitte]"));
        Assert.Equal("Alle aufklappen", Text(page, "[data-alle-abschnitte]"));
        Assert.Equal("false", page.Find("[data-alle-abschnitte]").GetAttribute("aria-expanded"));
        Assert.Equal("ab 09:01, an 09:14", sections[2].QuerySelector("[data-testid=kurz]")!.TextContent);
        Assert.Equal("2 Quellen", sections[3].QuerySelector("[data-testid=kurz]")!.TextContent);
        Assert.Equal("Termin: 08.12.2026 10:00, Bundeshaus, Bern", Text(page, "[data-testid=einleitung]"));
        Assert.Equal("Die Belege sind geprüft, es sind keine Mängel offen. Die Einzelheiten stehen im Prüfvermerk am Ende des Briefings.",
            Text(page, "[data-testid=geprueft] > p"));
    }

    [Fact]
    public async Task A_marked_sentence_opens_its_section()
    {
        var runId = await WaitingRunAsync(markdown: SectionedBriefing);
        var approval = (await fixture.Store.LoadApprovalAsync(runId, Token))!;
        await fixture.Store.SaveApprovalAsync(
            runId, approval with { OpenReviewIssues = [new ReviewIssue("S1", "Die SVP lehnte den Ausbau ab [2].", "Quelle sagt das nicht.", ReviewSeverity.Minor)] }, Token);

        var page = Render(runId.Value);

        var sections = page.FindAll("article details[data-abschnitt]");
        Assert.Equal([true, true, false, false], sections.Select(section => section.HasAttribute("open")));
        Assert.Equal("1 markierter Satz", sections[1].QuerySelector("[data-testid=markiert]")!.TextContent);
        Assert.Equal("4 Abschnitte · 1 markierter Satz", Text(page, "[data-testid=abschnitte]"));
        Assert.Equal("leicht", Text(page, "[data-testid=maengel] .abzeichen"));
    }

    private const string SectionedBriefing = """
        # Briefing: Ausbau Bahninfrastruktur

        Termin: 08.12.2026 10:00, Bundeshaus, Bern

        ## Worum geht es

        Der Bundesrat beantragt 16,4 Milliarden Franken [1].

        ## Positionen

        Die SVP lehnte den Ausbau ab [2].

        ## Anreise

        **Empfehlung:** ab 08.12.2026 09:01 Muri bei Bern, an 09:14 Bern

        ## Quellen

        - [1] 23.055 Ausbau Bahninfrastruktur, https://www.parlament.ch/de/ratsbetrieb/suche-curia-vista/geschaeft?AffairId=20230055
        - [2] Roth David (S), Nationalrat, 26.02.2024, https://www.parlament.ch/de/ratsbetrieb/amtliches-bulletin#votum3
        """;

    private const string BriefingWithNote = """
        # Briefing: Ausbau Bahninfrastruktur

        Termin: 08.12.2026 10:00, Bundeshaus, Bern

        ## Worum geht es

        Der Bundesrat beantragt 16,4 Milliarden Franken [1].

        ## Prüfvermerk

        Entfernte Sätze:

        - «Die Vernehmlassung wurde eröffnet.» (mehrere Sätze in einem Eintrag)

        ## Quellen

        - [1] 23.055 Ausbau Bahninfrastruktur, https://www.parlament.ch/de/ratsbetrieb/suche-curia-vista/geschaeft?AffairId=20230055
        """;

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Removed_sentences_open_the_check_note_that_names_them(int removed, bool open)
    {
        // Usability task 2.2 of spec 003, U1: the notice said «ohne Beleg» for a sentence removed for its form, and the
        // sentence stood only in the closed «Prüfvermerk».
        var runId = await WaitingRunAsync(removed: removed, markdown: BriefingWithNote);
        var approval = (await fixture.Store.LoadApprovalAsync(runId, Token))!;
        await fixture.Store.SaveApprovalAsync(runId, approval with { Passed = false }, Token);

        var page = Render(runId.Value);

        var note = page.FindAll("article details[data-abschnitt]").Single(section => section.QuerySelector("summary h2 > span")!.TextContent.Trim() == "Prüfvermerk");
        Assert.Equal(open, note.HasAttribute("open"));
        var sentences = page.FindAll("[data-testid=hinweis] > p").Select(p => p.TextContent.Trim()).ToList();
        Assert.DoesNotContain(sentences, sentence => sentence.Contains("ohne Beleg", StringComparison.Ordinal));
        // The failed check is said only when no removal explains it.
        Assert.Equal(open ? ["1 Satz wurde entfernt, weil Weibel ihn nicht prüfen konnte. Welcher und warum, steht im Prüfvermerk (aufgeklappt)."] : ["Die Prüfung der Belege ist nicht bestanden."], sentences);
    }

    [Fact]
    public async Task After_a_rejection_the_decision_comes_again_and_is_not_shown_as_done()
    {
        // Usability task 2.2 of spec 003, U3: while the author rewrote, «Deine Freigabe» was ticked as done.
        var runId = await WaitingRunAsync();
        var page = Render(runId.Value);
        gate.Close();

        await Click(page, "Ablehnen mit Kommentar");
        await Type(page, "#kommentar", "Bitte die Position des Bundesrats ergänzen.");
        await Click(page, "Ablehnung senden");
        await RunCoordinatorTests.UntilAuthorStarted(coordinator, runId);

        page.WaitForAssertion(() => Assert.Equal("active", page.Find("[data-step=Author]").GetAttribute("data-step-state")), TimeSpan.FromSeconds(20));
        Assert.Equal("pending", page.Find("[data-step=Approval]").GetAttribute("data-step-state"));
        Assert.Single(page.FindAll("[data-step-state=active]"));
        gate.Open();
        page.WaitForAssertion(() => Assert.Equal("wartet auf dich", Text(page, "[data-testid=status]")), TimeSpan.FromSeconds(20));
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
        Assert.Empty(page.FindAll("[data-testid=aktionsleiste]"));
        Assert.Empty(Blocklist.Words(page.Markup));
        await Click(page, "Ja, freigeben");

        page.WaitForAssertion(() => Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind bereit.", Text(page, "[data-testid=ergebnis]")), TimeSpan.FromSeconds(20));
        Assert.Empty(page.FindAll("[data-step]"));
        Assert.True(File.Exists(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile)));
    }

    [Fact]
    public async Task A_run_of_the_cli_approved_in_the_browser_shows_its_progress_and_result()
    {
        var runId = await RunCoordinatorDecisionTests.WaitingCliRunAsync(fixture);
        var page = Render(runId.Value);
        Assert.Null(coordinator.Get(runId));

        await Click(page, "Freigeben");

        page.WaitForAssertion(() => Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind bereit.", Text(page, "[data-testid=ergebnis]")), TimeSpan.FromSeconds(20));
        Assert.Empty(page.FindAll("[data-step]"));
        Assert.Equal("im Browser", Text(page, "[data-testid=entschieden]"));
        Assert.Equal("im Terminal", Text(page, "[data-testid=gestartet]"));
        Assert.Equal("freigegeben", Text(page, "[data-testid=status]"));
    }

    [Fact]
    public async Task Approving_without_open_defects_needs_no_question()
    {
        var runId = await WaitingRunAsync();
        var page = Render(runId.Value);
        Assert.Empty(page.FindAll("[data-testid=hinweis]"));
        Assert.StartsWith("Die Belege sind geprüft, es sind keine Mängel offen.", Text(page, "[data-testid=geprueft] > p"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=maengel]"));

        await Click(page, "Freigeben");

        page.WaitForAssertion(() => Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind bereit.", Text(page, "[data-testid=ergebnis]")), TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task A_rejection_needs_a_comment_then_shows_the_progress_and_the_new_version()
    {
        var runId = await WaitingRunAsync(openIssues: 1);
        var page = Render(runId.Value);

        await Click(page, "Ablehnen mit Kommentar");
        Assert.Empty(page.FindAll("[data-testid=aktionsleiste]"));
        await Click(page, "Ablehnung senden");
        Assert.Equal("Bitte schreibe einen Kommentar: Was soll Weibel ändern?", Text(page, "#kommentar-fehler"));
        Assert.Empty(Blocklist.Words(page.Markup));
        Assert.Equal("true", page.Find("#kommentar").GetAttribute("aria-invalid"));
        Assert.Contains("kommentar-fehler", page.Find("#kommentar").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(runId, Token))!.Status);

        await Type(page, "#kommentar", "Bitte die Position des Bundesrats ergänzen.");
        await Click(page, "Ablehnung senden");

        page.WaitForAssertion(() => Assert.StartsWith("Abgelehnt: 1 von 3 Mal.", Text(page, "[data-testid=ablehnungen]"), StringComparison.Ordinal), TimeSpan.FromSeconds(20));
        Assert.Equal("wartet auf dich", Text(page, "[data-testid=status]"));

        // Usability task 2.2, B2: the new version shows the comment it answers.
        var comment = page.Find("[data-testid=letzter-kommentar]");
        Assert.Contains("Dein Kommentar zur Ablehnung 1", comment.TextContent, StringComparison.Ordinal);
        Assert.Contains("«Bitte die Position des Bundesrats ergänzen.»", comment.TextContent, StringComparison.Ordinal);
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

        Assert.StartsWith("Dieses Briefing wartet im Terminal auf deine Entscheidung.", Text(page, "[data-testid=gesperrt]"), StringComparison.Ordinal);
        Assert.False(HasButton(page, "Freigeben"));
        Assert.Empty(page.FindAll("[data-testid=aktionsleiste]"));
        Assert.NotEmpty(page.FindAll("article details"));
        Assert.Empty(Blocklist.Words(page.Markup));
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
        Assert.Equal("Freigegeben: Briefing und Kalenderdatei sind bereit.", Text(page, "[data-testid=ergebnis]"));
        Assert.Equal("0", Text(page, "[data-testid=revisionen]"));
        // Usability task 2.2 of spec 003, U5: the automatic rounds, not the person's rejections.
        Assert.Equal("Nach Prüfung überarbeitet", page.Find("[data-testid=revisionen]").PreviousElementSibling!.TextContent);
        Assert.Equal("0", Text(page, "[data-testid=ablehnungen]"));
        Assert.Equal("im Terminal", Text(page, "[data-testid=gestartet]"));
        Assert.Matches(@"^\d{2}\.\d{2}\.\d{4} \d{2}:\d{2}$", Text(page, "[data-testid=freigegeben]"));
        Assert.Equal("im Terminal", Text(page, "[data-testid=entschieden]"));
        // When it was created, as date and time of run.json (task 2.1, finding 10).
        Assert.Matches(@"^\d{2}\.\d{2}\.\d{4} \d{2}:\d{2}$", Text(page, "[data-testid=erstellt]"));
        Assert.Matches(@"^\d+:\d{2}$", Text(page, "[data-testid=dauer]"));
        Assert.Empty(page.FindAll("[data-step]"));

        // AK-4.4 of spec 003: the two files are the main action; the report of the run is a technical detail.
        var downloads = page.FindAll("[data-testid=downloads] a");
        // Equally wide on a phone, side by side from 640 pixels (task 2.1, finding 8).
        Assert.All(downloads, link => Assert.Contains("w-full", link.ClassList));
        Assert.All(downloads, link => Assert.Contains("sm:w-auto", link.ClassList));
        Assert.Equal([$"runs/{runId}/files/briefing.md", $"runs/{runId}/files/anreise.ics"], downloads.Select(link => link.GetAttribute("href")));
        Assert.Equal(["briefing.md", "anreise.ics"], downloads.Select(link => link.GetAttribute("download")));
        Assert.Equal(["Briefing herunterladen", "Kalenderdatei herunterladen"], downloads.Select(link => link.TextContent.Trim()));
        Assert.All(downloads, link => Assert.Contains("knopf-haupt", link.ClassName, StringComparison.Ordinal));
        var report = page.Find("[data-technisch] [data-testid=bericht]");
        Assert.Equal("run-report.json", report.GetAttribute("download"));
        Assert.Matches(@"^\d+\.\d{2} USD", Text(page, "[data-technisch] [data-testid=kosten]"));
        Assert.Empty(Blocklist.Words(page.Markup));
        Assert.Empty(page.FindAll("[data-testid=fehlend]"));
        Assert.StartsWith("Öffne die Kalenderdatei nach dem Herunterladen", Text(page, "[data-testid=kalender-hinweis]"), StringComparison.Ordinal);

        var article = page.Find("article[aria-label='Freigegebenes Briefing']");
        Assert.Contains("stolzes Eisenbahnland", article.TextContent, StringComparison.Ordinal);
        Assert.Empty(article.QuerySelectorAll("mark"));

        // No decision any more: the only button opens and closes the sections.
        Assert.Equal(["Alle aufklappen"], page.FindAll("button").Select(button => button.TextContent.Trim()));
        Assert.Equal([true], page.FindAll("article details").Take(1).Select(section => section.HasAttribute("open")));
    }

    [Fact]
    public async Task An_approved_run_without_its_report_shows_what_is_there()
    {
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        File.Delete(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.ReportFile));

        var page = Render(runId.Value);

        Assert.Contains("keine Zusammenfassung", Text(page, "[data-testid=ohne-bericht]"), StringComparison.Ordinal);
        Assert.Equal(["briefing.md", "anreise.ics"], page.FindAll("[data-testid=downloads] a").Select(link => link.GetAttribute("download")));
        Assert.Empty(page.FindAll("[data-testid=fehlend]"));
        Assert.Empty(page.FindAll("[data-testid=bericht]"));
        Assert.NotEmpty(page.FindAll("article"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task An_approved_run_without_its_calendar_file_says_so()
    {
        var runId = await RunCoordinatorDecisionTests.ApprovedCliRunAsync(fixture);
        File.Delete(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.CalendarFile));

        var page = Render(runId.Value);

        Assert.Equal(["briefing.md"], page.FindAll("[data-testid=downloads] a").Select(link => link.GetAttribute("download")));
        Assert.StartsWith("Nicht vorhanden: anreise.ics.", Text(page, "[data-testid=fehlend]"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=kalender-hinweis]"));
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
        Assert.Equal("Traces im Aspire Dashboard", page.Find("[data-testid=traces]").PreviousElementSibling!.TextContent);
        Assert.NotNull(page.Find("[data-testid=traces]").Closest("details[data-technisch]"));
    }

    [Fact]
    public async Task An_interrupted_briefing_says_so_and_offers_a_new_one()
    {
        var runId = await SaveAsync(RunStatus.Running);

        var page = Render(runId.Value);

        Assert.Equal("unterbrochen", Text(page, "[data-testid=status]"));
        Assert.StartsWith(RunPageText.InterruptedTitle, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Contains(RunPageText.InterruptedText, Text(page, "[data-testid=meldung]"), StringComparison.Ordinal);
        Assert.Equal("Neues Briefing", page.Find("[data-testid=meldung] a").TextContent);
        Assert.Empty(page.FindAll("[data-testid=terminal]"));
        Assert.Equal("1:35", Text(page, "[data-testid=zeit]"));
        Assert.Empty(page.FindAll("button"));
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Theory]
    [InlineData("nicht-da")]
    [InlineData("..%2Frun.json")]
    [InlineData("20261203-090000-abcd")]
    public void An_unknown_briefing_is_not_found_with_a_way_on(string id)
    {
        var page = Render(id);

        Assert.Equal("Briefing nicht gefunden", Text(page, "h1"));
        Assert.Equal("Neues Briefing", page.Find("main a, p a").TextContent);
        Assert.Empty(Blocklist.Words(page.Markup));
    }
}
