using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Tests.Runs;

/// <summary>
/// The web UI re-reads run.json every few seconds while a run writes it (spec 002, task 2.1): on Windows a replace of a
/// file that is being read failed with an IOException and could end the run with an error.
/// </summary>
[Collection(nameof(ActivityTests))]
public class RunStoreSharingTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<RunRecord> WaitingRunAsync(RunFixture fixture)
    {
        var launcher = new RunLauncher(fixture.Configuration(), new FixedTimeProvider(RunFixture.Now), RunFixture.Backends(), fixture.Http, RunSurface.Cli);
        await using var prepared = await launcher.PrepareAsync(RunFixture.Request, "test.brief", Token);
        var result = await prepared.RunAsync(NoApprovalPrompt.Instance, Token);
        return (await fixture.Store.LoadAsync(result.RunId, Token))!;
    }

    [Fact]
    public async Task Saving_while_the_store_reads_the_same_run_never_fails()
    {
        await using var fixture = new RunFixture();
        var record = await WaitingRunAsync(fixture);
        Assert.True(RunId.TryParse(record.RunId, out var runId));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);

        // Two pages of the web UI that read far more often than the 5 seconds of the real one.
        var readers = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            var reads = 0;
            while (!stop.IsCancellationRequested)
            {
                Assert.NotNull(await fixture.Store.LoadAsync(runId, Token));
                reads++;
                await Task.Delay(5, CancellationToken.None);
            }

            return reads;
        }, Token)).ToList();

        for (var i = 0; i < 100; i++)
        {
            await fixture.Store.SaveAsync(record with { Message = $"Fassung {i}" }, Token);
        }

        await stop.CancelAsync();
        Assert.All(await Task.WhenAll(readers), reads => Assert.True(reads > 0));
        Assert.Equal("Fassung 99", (await fixture.Store.LoadAsync(runId, Token))!.Message);
    }

    [Fact]
    public async Task A_save_waits_briefly_for_a_foreign_reader_that_does_not_share_delete()
    {
        await using var fixture = new RunFixture();
        var record = await WaitingRunAsync(fixture);
        Assert.True(RunId.TryParse(record.RunId, out var runId));
        var path = Path.Combine(fixture.Store.RunDirectory(runId), "run.json");

        var foreign = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var release = Task.Run(async () =>
        {
            await Task.Delay(150, Token);
            await foreign.DisposeAsync();
        }, Token);

        await fixture.Store.SaveAsync(record with { Message = "nach dem Leser" }, Token);
        await release;

        Assert.Equal("nach dem Leser", (await fixture.Store.LoadAsync(runId, Token))!.Message);
    }
}
