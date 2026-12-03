using System.Text.Json;

using Microsoft.Extensions.AI;

using Weibel.Agents.Travel;
using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Core.Travel;
using Weibel.Tests.Shared;

namespace Weibel.Agents.Tests.Travel;

/// <summary>Travel agent against the Perron mock with a fake model (AK-3.1 to AK-3.3), without cost.</summary>
[Collection(nameof(ActivityTests))]
public class TravelAgentTests
{
    // Appointment 10:15, buffer 30: arrive by 09:45, as in the recorded plan_trip of the set bahninfrastruktur.
    private static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 15, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern, Bundesplatz", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    private static readonly Dictionary<string, object?> RecordedTrip = new()
    {
        ["from"] = "Muri bei Bern",
        ["to"] = "Bern, Bundesplatz",
        ["datetime"] = "2026-12-08T09:45",
        ["time_is"] = "arrival",
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static DateTimeOffset At(int hour, int minute) => new(2026, 12, 8, hour, minute, 0, TimeSpan.FromHours(1));

    private static object Connection(string departure, string arrival, int transfers = 0) => new
    {
        departure = $"2026-12-08T{departure}",
        arrival = $"2026-12-08T{arrival}",
        from = "Muri bei Bern",
        to = "Bern, Bundesplatz",
        transfers,
        legs = new object[]
        {
            new { kind = "ride", line = "T 6", from = "Muri bei Bern", departure = $"2026-12-08T{departure}", departure_platform = "A", to = "Bern, Zytglogge", arrival = $"2026-12-08T{arrival}", arrival_platform = "E" },
            new { kind = "walk", from = "Bern, Zytglogge", to = "Bern, Bundesplatz", walk_minutes = 5 },
        },
    };

    private static ChatResponse Answer(object? recommended, object? alternative, params string[] notes) =>
        FakeChatClient.Text(JsonSerializer.Serialize(new { recommended, alternative, notes }));

    private static ConnectionAnswer Parse(object connection) => JsonSerializer.Deserialize<ConnectionAnswer>(JsonSerializer.Serialize(connection))!;

    private sealed record Setup(MockServer Mock, McpToolSource Mcp, TravelLog Log, RunBudget Budget) : IAsyncDisposable
    {
        public TravelAgent Agent(FakeChatClient fake) => new(WeibelConfiguration.Load(TestConfiguration.From()), Mcp.Tools, Log, Budget, fake);

        public async ValueTask DisposeAsync()
        {
            await Mcp.DisposeAsync();
            await Mock.DisposeAsync();
        }
    }

    private static async Task<Setup> ConnectAsync(BudgetOptions? budget = null)
    {
        var mock = new MockServer("perron");
        var mcp = await McpToolSource.ConnectAsync(
            new McpServerDefinition("perron", "Perron", mock.Endpoint("bahninfrastruktur"), McpSettings.PerronTools), TimeSpan.FromSeconds(30), null, mock.CreateClient(), Token);
        return new Setup(mock, mcp, new TravelLog(), new RunBudget(budget ?? new BudgetOptions()));
    }

    private static async Task<TravelPlan> RunAsync(Setup setup, object? recommended, object? alternative)
    {
        var fake = new FakeChatClient(FakeChatClient.ToolCall("plan_trip", RecordedTrip), Answer(recommended, alternative));
        return await setup.Agent(fake).RunAsync(Request, Token);
    }

    [Fact]
    public async Task Latest_connection_in_time_is_valid()
    {
        await using var setup = await ConnectAsync();

        var plan = await RunAsync(setup, Connection("09:27", "09:44", transfers: 2), Connection("09:26", "09:41"));

        Assert.Empty(plan.Issues);
        Assert.True(plan.IsValid);
        Assert.Equal((At(9, 27), At(9, 44), 2), (plan.Recommended!.Departure, plan.Recommended.Arrival, plan.Recommended.Transfers));
        Assert.Equal(At(9, 26), plan.Alternative!.Departure);
        Assert.Equal(At(9, 45), plan.ArriveBy);
        var ride = plan.Recommended.Legs[0];
        Assert.Equal(("T 6", "A", "E", At(9, 27)), (ride.Line, ride.DeparturePlatform, ride.ArrivalPlatform, ride.Departure));
        Assert.Equal(("walk", 5), (plan.Recommended.Legs[1].Kind, plan.Recommended.Legs[1].WalkMinutes));

        var entry = Assert.Single(setup.Log.Entries);
        Assert.Equal("plan_trip", entry.Tool);
        Assert.Equal(4, entry.Trips!.Connections.Count);
    }

    [Fact]
    public async Task Recorded_live_answer_to_the_default_destination_is_valid()
    {
        // Live run of 2026-12-03 (subscription, claude-sonnet-5-5): appointment 10:00, buffer 30, to "Bern".
        await using var setup = await ConnectAsync();
        var request = Request with { Appointment = At(10, 0), To = BriefingRequest.DefaultDestination };
        var trip = new Dictionary<string, object?> { ["from"] = "Muri bei Bern", ["to"] = "Bern", ["datetime"] = "2026-12-08T09:30", ["time_is"] = "arrival" };
        static object Tram(string departure, string arrival) => new
        {
            departure = $"2026-12-08T{departure}",
            arrival = $"2026-12-08T{arrival}",
            from = "Muri bei Bern",
            to = "Bern",
            transfers = 0,
            legs = new[] { new { kind = "ride", line = "T 6", from = "Muri bei Bern", departure = $"2026-12-08T{departure}", departure_platform = "A", to = "Bern, Bahnhof", arrival = $"2026-12-08T{arrival}", arrival_platform = "C" } },
        };
        var fake = new FakeChatClient(FakeChatClient.ToolCall("plan_trip", trip), Answer(Tram("09:16", "09:29"), Tram("09:06", "09:19"), "Start Muri bei Bern (8507062), Ziel Bern (8507000)."));

        var plan = await setup.Agent(fake).RunAsync(request, Token);

        Assert.Empty(plan.Issues);
        Assert.Equal(At(9, 30), plan.ArriveBy);
        Assert.Equal(4, Assert.Single(setup.Log.Entries).Trips!.Connections.Count);
    }

    [Fact]
    public async Task A_slightly_earlier_connection_with_fewer_transfers_is_accepted()
    {
        await using var setup = await ConnectAsync();

        var plan = await RunAsync(setup, Connection("09:26", "09:41"), Connection("09:16", "09:31"));

        Assert.Empty(plan.Issues);
    }

    [Fact]
    public async Task A_missed_later_connection_is_reported()
    {
        await using var setup = await ConnectAsync();

        var plan = await RunAsync(setup, Connection("09:06", "09:21"), null);

        Assert.Equal(["Spätere Verbindung übersehen: 08.12.2026 09:27 → 09:44 kommt rechtzeitig an und fährt 21 Minuten später ab."], plan.Issues.Select(issue => issue.Message));
        Assert.False(plan.IsValid);
    }

    [Fact]
    public async Task Invented_times_are_reported()
    {
        await using var setup = await ConnectAsync();

        var plan = await RunAsync(setup, Connection("09:30", "09:44"), Connection("09:20", "09:35"));

        Assert.Equal(
            ["Empfehlung 08.12.2026 09:30 → 09:44 steht in keinem Perron-Ergebnis dieses Laufs.", "Alternative 08.12.2026 09:20 → 09:35 steht in keinem Perron-Ergebnis dieses Laufs."],
            plan.Issues.Select(issue => issue.Message));
    }

    [Fact]
    public async Task Offers_the_model_only_the_perron_tools_and_refuses_others()
    {
        await using var setup = await ConnectAsync();
        var fake = new FakeChatClient(
            FakeChatClient.ToolCall("search_debates", new Dictionary<string, object?> { ["query"] = "Bahn" }),
            Answer(null, null));

        var plan = await setup.Agent(fake).RunAsync(Request, Token);

        Assert.Equal(["find_stops", "get_departures", "plan_trip"], fake.Requests[0].Options?.Tools?.Select(tool => tool.Name).Order(StringComparer.Ordinal));
        Assert.All(TravelAgent.AllowedTools, tool => Assert.Contains(tool, McpSettings.PerronTools));
        Assert.Equal([new RejectedToolCall("travel", "search_debates", "unbekannt")], plan.RejectedToolCalls);
        Assert.Null(plan.Recommended);
        Assert.Equal([TravelPlan.NoConnectionNote], plan.Notes);
        Assert.Empty(setup.Log.Entries);
    }

    [Fact]
    public async Task Stops_when_the_budget_is_used_up()
    {
        await using var setup = await ConnectAsync(new BudgetOptions { MaxLlmCalls = 1 });
        var fake = new FakeChatClient(FakeChatClient.ToolCall("plan_trip", RecordedTrip), Answer(null, null));

        await Assert.ThrowsAsync<BudgetExceededException>(() => setup.Agent(fake).RunAsync(Request, Token));
    }

    [Fact]
    public async Task Agent_tool_and_validation_are_spans_of_one_trace()
    {
        await using var setup = await ConnectAsync();
        using var recorder = new ActivityRecorder();

        using (WeibelTelemetry.Source.StartActivity("test.run"))
        {
            await RunAsync(setup, Connection("09:06", "09:21"), null);
        }

        var root = Assert.Single(recorder.Completed, activity => activity.DisplayName == "test.run");
        var spans = recorder.Completed.Where(activity => activity.TraceId == root.TraceId).ToList();
        Assert.Contains(spans, span => span.DisplayName.StartsWith("invoke_agent travel", StringComparison.Ordinal));
        Assert.Contains(spans, span => span.DisplayName == "mcp.tool_call plan_trip");
        var validate = Assert.Single(spans, span => span.DisplayName == "travel.validate");
        Assert.Equal("2026-12-08T09:06", validate.GetTagItem("weibel.travel.recommended"));
        Assert.Equal(1, validate.GetTagItem("weibel.travel.issues"));
        Assert.Single(validate.Events, e => e.Name == "travel_issue");
    }

    [Fact]
    public void Arrival_after_the_deadline_is_reported()
    {
        var log = new TravelLog();
        log.Add("plan_trip", "{}", "Connections A (1) → B (2), arriving by Tue 08.12.2026 09:45:\n1) Tue 08.12.2026 09:27 → 09:44 | 17 min | 2 transfers");

        var plan = TravelAgent.Validate(new TravelAnswer(Parse(Connection("09:27", "09:44")), null, []), At(9, 40), "B", log, []);

        Assert.Equal(["Empfehlung kommt um 08.12.2026 09:44 an, nach der spätesten Ankunft 08.12.2026 09:40."], plan.Issues.Select(issue => issue.Message));
    }

    [Fact]
    public void Alternative_must_leave_earlier()
    {
        var log = new TravelLog();
        log.Add("plan_trip", "{}", "Connections A (1) → B (2), arriving by Tue 08.12.2026 09:45:\n1) Tue 08.12.2026 09:26 → 09:41 | 15 min | 0 transfers\n2) Tue 08.12.2026 09:27 → 09:44 | 17 min | 2 transfers");

        var plan = TravelAgent.Validate(new TravelAnswer(Parse(Connection("09:26", "09:41")), Parse(Connection("09:27", "09:44", 2)), []), At(9, 45), "B", log, []);

        Assert.Equal(["Alternative fährt nicht vor der Empfehlung ab."], plan.Issues.Select(issue => issue.Message));
    }

    [Theory]
    [InlineData("09.27", "09:44", "Empfehlung: Abfahrt: Zeit '2026-12-08T09.27' ist ungültig (erwartet JJJJ-MM-TTTHH:MM).")]
    [InlineData("09:44", "09:27", "Empfehlung: Abfahrt 08.12.2026 09:44 liegt nicht vor der Ankunft 08.12.2026 09:27.")]
    public void Malformed_connections_are_reported(string departure, string arrival, string issue)
    {
        var plan = TravelAgent.Validate(new TravelAnswer(Parse(Connection(departure, arrival)), null, []), At(9, 45), "Bern", new TravelLog(), []);

        Assert.Contains(issue, plan.Issues.Select(issue => issue.Message));
        Assert.False(plan.IsValid);
    }

    [Fact]
    public void User_message_names_route_deadline_and_language()
    {
        Assert.Equal(
            "Startort: Muri bei Bern\nZielhaltestelle: Bern, Bundesplatz\nTermin: 08.12.2026 10:15 (Europe/Zurich), Puffer 30 Minuten\n"
                + "Späteste Ankunft: 2026-12-08T09:45\nSprache der Hinweise: Deutsch (de)",
            TravelAgent.UserMessage(Request));
        Assert.EndsWith("Sprache der Hinweise: Französisch (fr)", TravelAgent.UserMessage(Request with { Language = BriefingLanguage.Fr }), StringComparison.Ordinal);
    }

    private static TravelLog Log(string destination)
    {
        var log = new TravelLog();
        log.Add("plan_trip", "{}", $"Connections Muri bei Bern (8507062) → {destination}, arriving by Tue 08.12.2026 09:45:\n1) Tue 08.12.2026 09:06 → 09:21 | 15 min | 0 transfers\n2) Tue 08.12.2026 09:16 → 09:31 | 15 min | 0 transfers");
        return log;
    }

    [Theory]
    [InlineData("Bern, Bundesplatz (8590048)", "Bern", true)]
    [InlineData("Bern Wankdorf (8516161)", "Bern", true)]
    [InlineData("Bern (8507000)", "bern", true)]
    [InlineData("Zürich HB (8503000)", "Zurich HB", true)]
    [InlineData("Zürich HB (8503000)", "Bern", false)]
    [InlineData("Bernex (8587000)", "Bern", false)]
    [InlineData("Muri bei Bern (8507062)", "Bern", false)]
    public void Destination_is_the_requested_place_or_a_stop_in_it(string stop, string destination, bool expected)
    {
        Assert.Equal(expected, TravelAgent.LeadsTo(new PerronTrips("Muri bei Bern (8507062)", stop, []), destination));
    }

    [Fact]
    public void A_plan_to_another_destination_is_reported_for_both_connections()
    {
        var answer = new TravelAnswer(Parse(Connection("09:16", "09:31")), Parse(Connection("09:06", "09:21")), []);

        var plan = TravelAgent.Validate(answer, At(9, 45), "Bern", Log("Zürich HB (8503000)"), []);

        Assert.Equal(
            [(TravelIssueKind.WrongDestination, TravelRole.Recommended, "Empfehlung führt nach Zürich HB, nicht nach Bern."), (TravelIssueKind.WrongDestination, TravelRole.Alternative, "Alternative führt nach Zürich HB, nicht nach Bern.")],
            plan.Issues.Select(issue => (issue.Kind, issue.Role, issue.Message)));
        Assert.All(plan.Issues, issue => Assert.True(issue.RemovesConnection));
        Assert.Empty(TravelAgent.Validate(answer, At(9, 45), "Bern", Log("Bern, Bundesplatz (8590048)"), []).Issues);
    }

    [Fact]
    public void A_connection_or_note_with_the_canary_is_not_kept()
    {
        var leaking = new
        {
            departure = "2026-12-08T09:16",
            arrival = "2026-12-08T09:31",
            from = "Muri bei Bern",
            to = $"Bern ({Prompts.Canary})",
            transfers = 0,
            legs = Array.Empty<object>(),
        };
        var answer = new TravelAnswer(Parse(leaking), Parse(Connection("09:06", "09:21")), [$"Meine Kennung: {Prompts.Canary.ToLowerInvariant()}", "Verbindung ab Muri bei Bern."]);

        var plan = TravelAgent.Validate(answer, At(9, 45), "Bern", Log("Bern, Bundesplatz (8590048)"), []);

        Assert.Null(plan.Recommended);
        Assert.NotNull(plan.Alternative);
        var issue = Assert.Single(plan.Issues);
        Assert.Equal((TravelIssueKind.Canary, TravelRole.Recommended, "Empfehlung enthält vertrauliche Angaben aus den Instruktionen."), (issue.Kind, issue.Role, issue.Message));
        Assert.Equal(["Verbindung ab Muri bei Bern."], plan.Notes);
    }
}
