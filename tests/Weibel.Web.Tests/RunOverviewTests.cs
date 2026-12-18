using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Runs;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Saved runs for the list tests: run.json only, as the CLI or the web UI would leave it.</summary>
internal static class SavedRuns
{
    private static int counter;

    public static async Task<RunId> SaveAsync(
        RunStore store,
        RunStatus status,
        string subject = "Ausbau Bahninfrastruktur",
        int minutesAgo = 10,
        decimal cost = 0.42m,
        RunSurface origin = RunSurface.Cli,
        params string[] traces)
    {
        // Distinct, sortable ids: the store sorts by creation, then by id.
        var number = Interlocked.Increment(ref counter);
        Assert.True(RunId.TryParse($"20261203-08{number / 60 % 60:00}{number % 60:00}-{number:x4}", out var runId));
        var created = RunFixture.Now.AddMinutes(-minutesAgo);
        await store.SaveAsync(
            new RunRecord(
                runId.Value, status, subject, RunFixture.Request.Appointment, "de", created, created.AddSeconds(95),
                new BudgetUsage(7, 12000, 900, cost, true), 0, traces, null, Origin: origin),
            TestContext.Current.CancellationToken);
        return runId;
    }
}

/// <summary>The runs for the pages (spec 002, AK-4.1): newest first, and «unterbrochen» only for a run nobody works on.</summary>
public sealed class RunOverviewTests : IAsyncDisposable
{
    private readonly RunFixture fixture = new();
    private readonly RunCoordinator coordinator;
    private readonly RunOverview overview;

    public RunOverviewTests()
    {
        coordinator = RunCoordinatorTests.Coordinator(fixture);
        overview = new RunOverview(fixture.Store, coordinator);
    }

    public async ValueTask DisposeAsync()
    {
        await coordinator.StopAsync(CancellationToken.None);
        coordinator.Dispose();
        await fixture.DisposeAsync();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Runs_are_listed_newest_first_with_their_status()
    {
        var old = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, "Alt", minutesAgo: 60);
        var waiting = await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, "Neu", minutesAgo: 1);
        var failed = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Failed, "Mitte", minutesAgo: 30);

        var items = await overview.ListAsync(RunScope.Everyone, Token);

        Assert.Equal([waiting.Value, failed.Value, old.Value], items.Select(item => item.Record.RunId));
        Assert.Equal(["wartet auf dich", "Fehler", "freigegeben"], items.Select(item => item.StatusText));
        Assert.Equal([true, false, false], items.Select(item => item.Waiting));
        Assert.Equal("0.42 USD (geschätzt)", items[0].CostText);
    }

    [Fact]
    public async Task A_running_run_with_a_free_lock_is_interrupted_without_changing_run_json()
    {
        var runId = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Running);
        var before = await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), "run.json"), Token);

        var item = (await overview.LoadAsync(runId, RunScope.Everyone, Token))!;

        Assert.True(item.Interrupted);
        Assert.Equal("unterbrochen", item.StatusText);
        Assert.Equal(RunStatus.Running, item.Record.Status);
        Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), "run.json"), Token));
    }

    [Fact]
    public async Task A_running_run_whose_lock_another_process_holds_is_running()
    {
        var runId = await SavedRuns.SaveAsync(fixture.Store, RunStatus.Running);
        using var held = fixture.Store.TryLock(runId);

        var item = (await overview.LoadAsync(runId, RunScope.Everyone, Token))!;

        Assert.False(item.Interrupted);
        Assert.Equal("in Arbeit", item.StatusText);
    }

    [Fact]
    public async Task A_run_of_this_process_is_running()
    {
        var gate = new GateChatClient(RunFixture.Author());
        await using var fixture2 = new RunFixture();
        using var waiting = RunCoordinatorTests.Coordinator(fixture2, RunCoordinatorTests.Waiting(gate));
        var runId = (await waiting.StartAsync(RunCoordinatorTests.Input, Token)).RunId!;
        await RunCoordinatorTests.UntilAuthorStarted(waiting, runId);

        var item = (await new RunOverview(fixture2.Store, waiting).LoadAsync(runId, RunScope.Everyone, Token))!;

        Assert.False(item.Interrupted);
        gate.Open();
        await RunCoordinatorTests.EndOf(waiting, runId);
        await waiting.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Ended_runs_are_never_interrupted()
    {
        foreach (var status in Enum.GetValues<RunStatus>().Where(status => status != RunStatus.Running))
        {
            var runId = await SavedRuns.SaveAsync(fixture.Store, status);
            Assert.False((await overview.LoadAsync(runId, RunScope.Everyone, Token))!.Interrupted, status.ToString());
        }
    }

    [Theory]
    [InlineData("wartet", new[] { "wartet auf dich" })]
    [InlineData("abgebrochen", new[] { "abgebrochen (Budget)", "abgebrochen" })]
    [InlineData("unterbrochen", new[] { "unterbrochen" })]
    [InlineData("laeuft", new string[0])]
    [InlineData("nicht-abgeschlossen", new[] { "abgebrochen (Budget)", "abgebrochen", "unterbrochen" })]
    public async Task A_filter_selects_by_status(string slug, string[] expected)
    {
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.AwaitingApproval, minutesAgo: 1);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.BudgetExceeded, minutesAgo: 2);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Cancelled, minutesAgo: 3);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Running, minutesAgo: 4);
        await SavedRuns.SaveAsync(fixture.Store, RunStatus.Approved, minutesAgo: 5);

        var filter = RunFilter.Find(slug)!;

        Assert.Equal(expected, (await overview.ListAsync(RunScope.Everyone, Token)).Where(filter.Matches).Select(item => item.StatusText));
    }

    [Fact]
    public void An_unknown_filter_shows_all() => Assert.Null(RunFilter.Find("<script>"));
}
