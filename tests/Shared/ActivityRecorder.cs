using System.Collections.Concurrent;
using System.Diagnostics;

namespace Weibel.Tests.Shared;

/// <summary>Tests that listen to activities; they run alone so no other test adds spans.</summary>
#pragma warning disable xUnit1073 // Linked into every test project; not every project has activity tests.
[CollectionDefinition(nameof(ActivityTests), DisableParallelization = true)]
public sealed class ActivityTests;
#pragma warning restore xUnit1073

/// <summary>Records every finished activity of the sources whose name starts with the given prefix.</summary>
internal sealed class ActivityRecorder : IDisposable
{
    private readonly ActivityListener listener;
    private readonly ConcurrentQueue<Activity> completed = new();

    public ActivityRecorder(string sourcePrefix = "Weibel")
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name.StartsWith(sourcePrefix, StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = completed.Enqueue,
        };
        ActivitySource.AddActivityListener(listener);
    }

    public IReadOnlyList<Activity> Completed => [.. completed];

    public void Dispose() => listener.Dispose();
}
