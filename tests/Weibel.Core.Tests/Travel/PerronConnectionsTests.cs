using Weibel.Core.Travel;

namespace Weibel.Core.Tests.Travel;

/// <summary>Summary lines of Perron's compact format (the basis of the travel check, AK-3.2).</summary>
public class PerronConnectionsTests
{
    private static DateTimeOffset Zurich(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Reads_the_recorded_result()
    {
        const string text = """
            Connections Muri bei Bern (8507062) → Bern, Bundesplatz (8590048), arriving by Tue 08.12.2026 09:45:
            1) Tue 08.12.2026 09:06 → 09:21 | 15 min | 0 transfers
               T 6 to Bern, Fischermätteli: Muri bei Bern 09:06 pl. A → Bern, Zytglogge 09:16 pl. E
               walk 5 min to Bern, Bundesplatz
            4) Tue 08.12.2026 09:27 → 09:44 | 17 min | 2 transfers
               B 40 to Ittigen, Kappelisacker: Muri bei Bern 09:27 pl. A → Bern, Egghölzli 09:29 pl. C
            Fahrplandaten: opentransportdata.swiss
            """;

        var trips = PerronConnections.Parse(text);

        Assert.NotNull(trips);
        Assert.Equal("Muri bei Bern (8507062)", trips.From);
        Assert.Equal("Bern, Bundesplatz (8590048)", trips.To);
        Assert.Equal(
            [new PerronConnection(1, Zurich(2026, 12, 8, 9, 6), Zurich(2026, 12, 8, 9, 21), 0), new PerronConnection(4, Zurich(2026, 12, 8, 9, 27), Zurich(2026, 12, 8, 9, 44), 2)],
            trips.Connections);
    }

    [Fact]
    public void Reads_times_on_a_later_day_and_across_the_year()
    {
        const string text = """
            Connections Genève (8501008) → Romanshorn (8506131) via Zürich HB, leaving after Thu 31.12.2026 22:30:
            1) Thu 31.12.2026 22:41 → Fri 01.01. 01:12 | 2h 31min | 1 transfer
            2) Thu 31.12.2026 Fri 01.01. 00:05 → Fri 01.01. 02:40 | 2h 35min | 3 transfers
            """;

        var trips = PerronConnections.Parse(text)!;

        Assert.Equal("Romanshorn (8506131)", trips.To);
        Assert.Equal(new PerronConnection(1, Zurich(2026, 12, 31, 22, 41), Zurich(2027, 1, 1, 1, 12), 1), trips.Connections[0]);
        Assert.Equal(new PerronConnection(2, Zurich(2027, 1, 1, 0, 5), Zurich(2027, 1, 1, 2, 40), 3), trips.Connections[1]);
    }

    [Fact]
    public void Summer_time_has_its_own_offset()
    {
        var trips = PerronConnections.Parse("Connections A (1) → B (2), leaving now:\n1) Mon 15.06.2027 08:00 → 08:30 | 30 min | 0 transfers")!;

        Assert.Equal(TimeSpan.FromHours(2), trips.Connections[0].Departure.Offset);
    }

    [Theory]
    [InlineData("No connections found.\nFahrplandaten: opentransportdata.swiss")]
    [InlineData("\"Buchs\" matches several stops: Buchs AG (8502113), Buchs SG (8509411). Ask which one is meant.")]
    public void Results_without_connections_have_no_trips(string text)
    {
        Assert.Null(PerronConnections.Parse(text));
    }

    [Fact]
    public void Unreadable_summary_lines_are_skipped()
    {
        var trips = PerronConnections.Parse("Connections A (1) → B (2), leaving now:\n1) Mon 15.06.2027 ? → 08:30 | ? | 0 transfers\n2) Mon 15.06.2027 09:00 → 09:30 | 30 min | 0 transfers")!;

        Assert.Equal(2, Assert.Single(trips.Connections).Number);
    }
}
