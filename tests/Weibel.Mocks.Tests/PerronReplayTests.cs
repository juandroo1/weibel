using System.Text.Json.Nodes;

using Weibel.Core.Mcp.Fixtures;
using Weibel.Mocks.Replay;

using static Weibel.Tests.Shared.Recordings;

namespace Weibel.Mocks.Tests;

/// <summary>Perron replay (plan.md, section 3): exact arguments, otherwise the same stops with the nearest time (± 60 minutes).</summary>
public class PerronReplayTests
{
    private static readonly PerronReplay Replay = new(
    [
        Call("plan_trip", new JsonObject { ["from"] = "Muri bei Bern", ["to"] = "Bern, Bundesplatz", ["datetime"] = "2026-12-08T09:45", ["time_is"] = "arrival" }, Text("trip 09:45")),
        Call("plan_trip", new JsonObject { ["from"] = "Muri bei Bern", ["to"] = "Bern, Bundesplatz", ["datetime"] = "2026-12-08T08:30", ["time_is"] = "arrival" }, Text("trip 08:30")),
        Call("find_stops", new JsonObject { ["query"] = "Zürich HB", ["limit"] = 5 }, Text("stops Zürich")),
        Call("get_departures", new JsonObject { ["stop"] = "Bern", ["datetime"] = "2026-12-08T09:00" }, Text("board Bern")),
    ]);

    private static (string Text, bool Miss) Trip(JsonObject arguments)
    {
        var result = Replay.Call("plan_trip", arguments, empty: false);
        return (TextOf(result), result.Meta?.ContainsKey(McpFixtureFormat.FixtureMissMetaKey) == true);
    }

    private static JsonObject Arrival(string time, string to = "bern bundesplatz") =>
        new() { ["from"] = "MURI BEI BERN", ["to"] = to, ["datetime"] = $"2026-12-08T{time}", ["time_is"] = "arrival" };

    [Theory]
    [InlineData("09:45", "trip 09:45")]
    [InlineData("09:10", "trip 09:45")]
    [InlineData("09:05", "trip 08:30")]
    [InlineData("10:40", "trip 09:45")]
    public void Plan_trip_takes_the_same_stops_with_the_nearest_time(string time, string expected)
    {
        Assert.Equal((expected, false), Trip(Arrival(time)));
    }

    [Fact]
    public void Plan_trip_more_than_60_minutes_away_or_with_other_stops_is_a_miss()
    {
        var late = Trip(Arrival("10:46"));
        var other = Trip(Arrival("09:45", to: "Bern"));
        var departure = Trip(new JsonObject { ["from"] = "Muri bei Bern", ["to"] = "Bern, Bundesplatz", ["datetime"] = "2026-12-08T09:45" });

        Assert.All([late, other, departure], result => Assert.Equal(("No connections found.\nFahrplandaten: opentransportdata.swiss", true), result));
    }

    [Fact]
    public void Find_stops_matches_the_normalized_name()
    {
        Assert.Equal("stops Zürich", TextOf(Replay.Call("find_stops", new JsonObject { ["query"] = "zurich hb" }, empty: false)));
    }

    [Fact]
    public void Departures_use_the_nearest_time()
    {
        Assert.Equal("board Bern", TextOf(Replay.Call("get_departures", new JsonObject { ["stop"] = "Bern", ["datetime"] = "2026-12-08T09:30" }, empty: false)));
    }

    [Fact]
    public void Behaviour_empty_answers_like_the_server_without_miss()
    {
        var result = Replay.Call("plan_trip", Arrival("09:45"), empty: true);

        Assert.Equal("No connections found.\nFahrplandaten: opentransportdata.swiss", TextOf(result));
        Assert.Null(result.Meta);
    }
}
