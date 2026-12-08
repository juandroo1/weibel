using Weibel.Core.Llm;

namespace Weibel.Web.Health;

/// <summary>
/// Readiness of the language model (spec 003, AK-6.1), kept for 30 seconds like <see cref="McpStatus"/>, so that
/// pages, the coordinator and the health endpoint do not start the CLI on every request.
/// </summary>
public sealed class LlmStatus(LlmReadiness readiness, TimeProvider clock)
{
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim gate = new(1, 1);
    private (DateTimeOffset At, LlmReadinessResult Result)? cached;

    public async Task<LlmReadinessResult> GetAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cached is { } entry && clock.GetUtcNow() - entry.At < CacheDuration)
            {
                return entry.Result;
            }

            var result = await readiness.CheckAsync(cancellationToken);
            cached = (clock.GetUtcNow(), result);
            return result;
        }
        finally
        {
            gate.Release();
        }
    }
}
