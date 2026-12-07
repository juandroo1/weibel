using AngleSharp.Dom;

using Bunit;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Components.Pages;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Page «Lauf» (spec 002, task 1.2, AK-2.1 to AK-2.5) with fake models and the mocks, without cost.</summary>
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

    /// <summary>The page once run.json is read.</summary>
    private IRenderedComponent<Run> Render(string id)
    {
        var page = context.Render<Run>(parameters => parameters.Add(page => page.Id, id));
        page.WaitForAssertion(() => Assert.DoesNotContain("Lade Lauf", page.Markup, StringComparison.Ordinal));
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
        Assert.Empty(page.FindAll("button"));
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
    public async Task A_run_waiting_for_approval_points_to_the_terminal_for_now()
    {
        var runId = await SaveAsync(RunStatus.AwaitingApproval);

        var page = Render(runId.Value);

        Assert.Equal("wartet auf Freigabe", Text(page, "[data-testid=status]"));
        Assert.Contains($"weibel resume {runId}", page.Markup, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nicht-da")]
    [InlineData("..%2Frun.json")]
    [InlineData("20261203-090000-abcd")]
    public void An_unknown_run_is_not_found_with_a_way_on(string id)
    {
        var page = Render(id);

        Assert.Equal("Lauf nicht gefunden", Text(page, "h1"));
        Assert.Contains("Starte einen neuen Lauf.", page.Markup, StringComparison.Ordinal);
    }
}
