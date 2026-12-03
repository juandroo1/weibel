using Weibel.Core.Requests;

namespace Weibel.Core.Tests.Requests;

/// <summary>Fixed clock, Zurich time and run ids (AK-1.2, AK-1.3).</summary>
public class RequestTimeTests
{
    [Theory]
    [InlineData("2026-12-01T08:00", "2026-12-01T08:00:00+01:00")]
    [InlineData("2026-12-01T08:00:30", "2026-12-01T08:00:30+01:00")]
    [InlineData("2027-06-15T08:00", "2027-06-15T08:00:00+02:00")]
    [InlineData("2026-12-01T08:00+01:00", "2026-12-01T08:00:00+01:00")]
    [InlineData("2026-12-01T07:00Z", "2026-12-01T08:00:00+01:00")]
    [InlineData(" 2026-12-01T09:00+02:00 ", "2026-12-01T08:00:00+01:00")]
    public void Fixed_clock_reads_scenario_times(string value, string expected)
    {
        var clock = FixedTimeProvider.Parse(value);

        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), clock.GetUtcNow());
        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture).Offset, SwissTime.Now(clock).Offset);
    }

    [Theory]
    [InlineData("2026-12-01")]
    [InlineData("01.12.2026 08:00")]
    [InlineData("2026-12-01T25:00")]
    [InlineData("2027-03-28T02:30")]
    public void Fixed_clock_rejects_other_formats(string value)
    {
        Assert.Throws<FormatException>(() => FixedTimeProvider.Parse(value));
    }

    [Fact]
    public void Run_id_starts_with_the_time_in_zurich()
    {
        var runId = RunId.New(FixedTimeProvider.Parse("2027-03-02T07:45:12Z"));

        Assert.Matches(@"^20270302-084512-[0-9a-f]{4}$", runId.Value);
        Assert.Equal(runId.Value, runId.ToString());
    }

    [Fact]
    public void Run_ids_are_unique_and_parse_back()
    {
        var clock = FixedTimeProvider.Parse("2027-03-02T08:00");
        var ids = Enumerable.Range(0, 50).Select(_ => RunId.New(clock)).ToList();

        Assert.True(ids.Select(id => id.Value).Distinct().Count() > 45);
        Assert.All(ids, id =>
        {
            Assert.True(RunId.TryParse(id.Value, out var parsed));
            Assert.Equal(id, parsed);
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("../x")]
    [InlineData("20270302-084512-7F3A")]
    [InlineData("20270302-084512-7f3a/..")]
    [InlineData("20270302-084512-7f3a\n")]
    public void Run_id_rejects_anything_else(string? value)
    {
        Assert.False(RunId.TryParse(value, out var runId));
        Assert.Null(runId);
    }
}
