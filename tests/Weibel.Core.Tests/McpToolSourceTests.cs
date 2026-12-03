using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.AI;

using ModelContextProtocol;

using Weibel.Core.Mcp;
using Weibel.Core.Mcp.Fixtures;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests;

/// <summary>Weibel's MCP client (task 1.2): allowlist, recording, fixture_miss, timeout.</summary>
[Collection(nameof(ActivityTests))]
public class McpToolSourceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly AIFunctionArguments TripArguments = new()
    {
        ["from"] = "Muri bei Bern",
        ["to"] = "Bern, Bundesplatz",
        ["datetime"] = "2026-12-08T09:45",
        ["time_is"] = "arrival",
    };

    private static Task<McpToolSource> ConnectAsync(MockServer mock, string? set, string? recordDirectory = null, TimeSpan? timeout = null) =>
        McpToolSource.ConnectAsync(
            new McpServerDefinition(mock.Name, "Perron", mock.Endpoint(set), McpSettings.PerronTools),
            timeout ?? Timeout,
            recordDirectory,
            mock.CreateClient(),
            Token);

    private static AIFunction Tool(McpToolSource source, string name) => (AIFunction)source.Select(name).Single();

    [Fact]
    public async Task Select_returns_only_the_allowed_tools_and_rejects_unknown_ones()
    {
        await using var mock = new MockServer("perron");
        await using var source = await ConnectAsync(mock, null);

        Assert.Equal(["find_stops", "plan_trip"], source.Select("plan_trip", "find_stops").Select(tool => tool.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Perron bietet search_debates nicht an.", Assert.Throws<InvalidOperationException>(() => source.Select("search_debates")).Message);
    }

    [Fact]
    public async Task Tools_keep_the_schema_of_the_server()
    {
        await using var mock = new MockServer("perron");
        await using var source = await ConnectAsync(mock, null);

        var recorded = JsonNode.Parse(File.ReadAllText(Path.Combine(MockServer.FixturesDirectory, "perron", "server.json")))!["tools"]!.AsArray()
            .Single(tool => tool!["name"]!.GetValue<string>() == "plan_trip")!;
        Assert.True(JsonNode.DeepEquals(recorded["inputSchema"], JsonNode.Parse(Tool(source, "plan_trip").JsonSchema.GetRawText())));
    }

    [Fact]
    public async Task Recordings_replay_unchanged_in_a_new_set()
    {
        using var recording = new FixtureDirectory();
        var recordDirectory = recording.Path("sets", "aufnahme");
        object? original;
        await using (var mock = new MockServer("perron"))
        await using (var source = await ConnectAsync(mock, "bahninfrastruktur", recordDirectory))
        {
            original = await Tool(source, "plan_trip").InvokeAsync(TripArguments, Token);
        }

        var line = Assert.Single(File.ReadAllLines(Path.Combine(recordDirectory, "perron", McpFixtureFormat.CallsFileName)));
        var call = JsonSerializer.Deserialize<RecordedCall>(line, McpJsonUtilities.DefaultOptions)!;
        Assert.Equal("plan_trip", call.Tool);
        Assert.Equal("arrival", call.Arguments["time_is"]!.GetValue<string>());
        var snapshot = JsonSerializer.Deserialize<McpServerSnapshot>(File.ReadAllText(Path.Combine(recordDirectory, "perron", McpFixtureFormat.ServerFileName)), McpJsonUtilities.DefaultOptions)!;
        Assert.Equal("perron-rich", snapshot.ServerInfo.Name);
        Assert.Equal(3, snapshot.Tools.Count);

        await using var replayMock = new MockServer("perron", recording.Root.FullName);
        await using var replay = await ConnectAsync(replayMock, "aufnahme");
        var replayed = await Tool(replay, "plan_trip").InvokeAsync(TripArguments, Token);

        Assert.Equal(Assert.IsType<TextContent>(original).Text, Assert.IsType<TextContent>(replayed).Text);
    }

    [Fact]
    public async Task Fixture_miss_becomes_a_span_event_and_the_model_does_not_see_it()
    {
        using var activities = new ActivityRecorder();
        await using var mock = new MockServer("perron");
        await using var source = await ConnectAsync(mock, "bahninfrastruktur");

        var hit = await Tool(source, "plan_trip").InvokeAsync(TripArguments, Token);
        var miss = await Tool(source, "find_stops").InvokeAsync(new AIFunctionArguments { ["query"] = "Lugano" }, Token);

        Assert.Equal("No stops found.\nFahrplandaten: opentransportdata.swiss", Assert.IsType<TextContent>(miss).Text);
        Assert.IsType<TextContent>(hit);
        var spans = activities.Completed.Where(activity => activity.OperationName.StartsWith("mcp.tool_call", StringComparison.Ordinal)).ToList();
        Assert.Equal(["mcp.tool_call plan_trip", "mcp.tool_call find_stops"], spans.Select(span => span.OperationName));
        Assert.Empty(spans[0].Events);
        var missEvent = Assert.Single(spans[1].Events);
        Assert.Equal(WeibelMcpTool.FixtureMissEvent, missEvent.Name);
        Assert.Contains("find_stops", missEvent.Tags.Single(tag => tag.Key == "reason").Value as string, StringComparison.Ordinal);
        Assert.Equal(true, spans[1].GetTagItem("weibel.fixture_miss"));
    }

    [Fact]
    public void Taking_the_miss_marker_keeps_other_metadata()
    {
        var result = new ModelContextProtocol.Protocol.CallToolResult
        {
            Meta = new JsonObject { [McpFixtureFormat.FixtureMissMetaKey] = "grund", ["other"] = 1 },
        };

        Assert.Equal("grund", WeibelMcpTool.TakeFixtureMiss(result));
        Assert.Equal("""{"other":1}""", result.Meta!.ToJsonString());
        Assert.Null(WeibelMcpTool.TakeFixtureMiss(result));
    }

    [Fact]
    public async Task Calls_longer_than_the_timeout_fail_with_a_clear_message()
    {
        using var fixtures = new FixtureDirectory().Set("langsam", new JsonObject { ["perron"] = new JsonObject { ["behavior"] = "timeout", ["delay_seconds"] = 10 } });
        await using var mock = new MockServer("perron", fixtures.Root.FullName);
        await using var source = await ConnectAsync(mock, "langsam", timeout: TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsAsync<TimeoutException>(async () => await Tool(source, "find_stops").InvokeAsync(new AIFunctionArguments { ["query"] = "Bern" }, Token));

        Assert.Equal("Perron: 'find_stops' hat nicht innerhalb von 1 s geantwortet.", exception.Message);
    }

    [Fact]
    public async Task Unavailable_server_fails_on_connect()
    {
        await using var mock = new MockServer("perron");

        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(mock, "perron-ausfall"));
    }
}

[CollectionDefinition(nameof(ActivityTests), DisableParallelization = true)]
public sealed class ActivityTests;

/// <summary>Collects the spans of Weibel's MCP client.</summary>
internal sealed class ActivityRecorder : IDisposable
{
    private readonly ActivityListener listener;

    public ActivityRecorder()
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == WeibelMcpTool.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = Completed.Add,
        };
        ActivitySource.AddActivityListener(listener);
    }

    public List<Activity> Completed { get; } = [];

    public void Dispose() => listener.Dispose();
}
