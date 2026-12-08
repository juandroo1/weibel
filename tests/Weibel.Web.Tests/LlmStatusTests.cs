using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Llm.ClaudeCode;
using Weibel.Tests.Shared;
using Weibel.Web.Health;

namespace Weibel.Web.Tests;

/// <summary>The readiness of the language model is kept for 30 seconds (plan.md of spec 003, section 2).</summary>
public class LlmStatusTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_cli_is_started_at_most_once_in_30_seconds()
    {
        var runner = FakeVersionRunner.Answering(new ProcessResult(0, FakeModelReadiness.Version, ""));
        var clock = new SteppingClock(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        var status = new LlmStatus(new LlmReadiness(new LlmOptions(), inContainer: false, runner), clock);

        await status.GetAsync(Token);
        clock.Advance(TimeSpan.FromSeconds(29));
        await status.GetAsync(Token);
        Assert.Single(runner.Calls);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True((await status.GetAsync(Token)).IsReady);
        Assert.Equal(2, runner.Calls.Count);
    }

    private sealed class SteppingClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset now = start;

        public void Advance(TimeSpan step) => now += step;

        public override DateTimeOffset GetUtcNow() => now;
    }
}
