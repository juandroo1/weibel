using ModelContextProtocol.Protocol;

using Weibel.Mocks;

// Replay mock MCP server (plan.md, section 3). Task 0.2: identity and tools/list from the fixture;
// replaying tool calls follows in task 1.2.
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

var fixture = MockFixture.Load(
    builder.Configuration[MockFixture.ServerVariable], builder.Configuration[MockFixture.FixturesDirectoryVariable]);

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = fixture.ServerInfo;
        options.ServerInstructions = fixture.Instructions;
    })
    .WithHttpTransport()
    .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = fixture.Tools }))
    .WithCallToolHandler((request, _) => ValueTask.FromResult(new CallToolResult
    {
        IsError = true,
        Content = [new TextContentBlock { Text = $"Mock: keine Aufzeichnung für '{request.Params?.Name}' (Replay folgt in Task 1.2)." }],
    }));

builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapMcp("/mcp");
app.MapHealthChecks("/health");

await app.RunAsync();
return 0;

/// <summary>Entry point, public for WebApplicationFactory in the tests.</summary>
public partial class Program;
