using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol.Protocol;

using Weibel.Mocks;
using Weibel.Mocks.Replay;

// Replay mock MCP server (plan.md, section 3): one application, one instance per server (WEIBEL_MOCK_SERVER).
// /mcp/<set> replays the fixture set tests/fixtures/sets/<set>; /mcp serves the tool list without recordings.
if (args.Contains("--healthcheck"))
{
    // One-shot probe for the Docker healthcheck (no curl in the runtime image).
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await probe.GetAsync(new Uri("http://127.0.0.1:8080/health"));
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (HttpRequestException)
    {
        return 1;
    }
    catch (TaskCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

var server = builder.Configuration[MockFixture.ServerVariable];
var fixturesDirectory = builder.Configuration[MockFixture.FixturesDirectoryVariable];
var fixture = MockFixture.Load(server, fixturesDirectory);
var sets = FixtureSets.Load(fixturesDirectory!, server!);
var replays = sets.Names.ToDictionary(name => name, name => (Set: Get(name), Replay: Replays.For(server!, Get(name).Calls, Get(name).OwnCalls)), StringComparer.Ordinal);
var withoutRecordings = (Set: FixtureSets.NoRecordings, Replay: Replays.For(server!, []));

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = fixture.ServerInfo;
        options.ServerInstructions = fixture.Instructions;
    })
    .WithHttpTransport(options => options.ConfigureSessionOptions = (context, sessionOptions, _) =>
    {
        // The set is fixed per session by the URL the client connected to.
        var name = context.GetRouteValue("set") as string;
        var (set, replay) = name is null ? withoutRecordings : replays[name];
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Weibel.Mocks.Replay");
        sessionOptions.Handlers.CallToolHandler = async (request, cancellationToken) =>
        {
            var tool = request.Params?.Name ?? "";
            var arguments = JsonSerializer.SerializeToNode(request.Params?.Arguments ?? new Dictionary<string, JsonElement>())?.AsObject() ?? [];
            if (set.Setup.Behavior == ServerBehavior.Timeout)
            {
                await Task.Delay(TimeSpan.FromSeconds(set.Setup.DelaySeconds), cancellationToken);
            }

            var result = replay.Call(tool, arguments, empty: set.Setup.Behavior == ServerBehavior.Empty);
            if (result.Meta?[Weibel.Core.Mcp.Fixtures.McpFixtureFormat.FixtureMissMetaKey] is { } reason)
            {
                MockLog.FixtureMiss(logger, server!, set.Name, reason.ToString());
            }

            return result;
        };
        return Task.CompletedTask;
    })
    .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = fixture.Tools }))
    .WithCallToolHandler((_, _) => ValueTask.FromResult(new CallToolResult()));

builder.Services.AddHealthChecks();

var app = builder.Build();

// Unknown set: 404; behaviour "unavailable": 503, as if the server were down.
app.UseRouting();
app.Use(async (context, next) =>
{
    if (context.GetRouteValue("set") is string name)
    {
        if (!replays.TryGetValue(name, out var entry))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsync($"Unbekanntes Fixture-Set '{name}'.");
            return;
        }

        if (entry.Set.Setup.Behavior == ServerBehavior.Unavailable)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
    }

    await next(context);
});

app.MapMcp("/mcp/{set}");
app.MapMcp("/mcp");
app.MapHealthChecks("/health");

await app.RunAsync();
return 0;

ServerSet Get(string name) => sets.TryGet(name, out var set) ? set : throw new InvalidOperationException(name);

/// <summary>Entry point, public for WebApplicationFactory in the tests.</summary>
public partial class Program;

internal static partial class MockLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "fixture_miss {Server} set '{Set}': {Reason}")]
    public static partial void FixtureMiss(ILogger logger, string server, string set, string reason);
}
