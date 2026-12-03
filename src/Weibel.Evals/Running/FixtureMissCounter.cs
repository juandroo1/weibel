using System.Diagnostics;

using Weibel.Core.Telemetry;

namespace Weibel.Evals.Running;

/// <summary>Counts the events <c>fixture_miss</c> of Weibel's MCP client (plan.md, section 3), for the metrics of the evals.</summary>
public sealed class FixtureMissCounter : IDisposable
{
    public const string EventName = "fixture_miss";

    private readonly ActivityListener listener;
    private int count;

    public FixtureMissCounter()
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name.StartsWith(WeibelTelemetry.SourceName, StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                foreach (var activityEvent in activity.Events)
                {
                    if (activityEvent.Name == EventName)
                    {
                        Interlocked.Increment(ref count);
                    }
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
    }

    public int Count => Volatile.Read(ref count);

    public void Dispose() => listener.Dispose();
}
