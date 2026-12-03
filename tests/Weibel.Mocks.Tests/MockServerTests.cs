using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

using Weibel.Core;
using Weibel.Core.Mcp.Fixtures;
using Weibel.Mocks;
using Weibel.Tests.Shared;

namespace Weibel.Mocks.Tests;

/// <summary>The mock serves identity and tools/list of the recorded server unchanged (plan.md, section 3).</summary>
public class MockServerTests
{
    public static TheoryData<string> Servers => [.. MockFixture.KnownServers];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static JsonObject RecordedFixture(string server) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(MockServer.FixturesDirectory, server, MockFixture.FileName)))!.AsObject();

    private static Task<McpClient> ConnectAsync(MockServer mock) => mock.ConnectAsync(null, Token);

    [Theory]
    [MemberData(nameof(Servers))]
    public async Task Lists_the_recorded_tools_unchanged(string server)
    {
        await using var mock = new MockServer(server);
        await using var client = await ConnectAsync(mock);

        var tools = await client.ListToolsAsync(cancellationToken: Token);

        var listed = JsonSerializer.SerializeToNode(tools.Select(tool => tool.ProtocolTool).ToList(), McpJsonUtilities.DefaultOptions);
        Assert.True(JsonNode.DeepEquals(RecordedFixture(server)["tools"], listed), $"tools/list of the mock differs from the {server} fixture");
    }

    [Theory]
    [MemberData(nameof(Servers))]
    public async Task Reports_the_recorded_server_identity_and_instructions(string server)
    {
        var recorded = RecordedFixture(server);
        await using var mock = new MockServer(server);
        await using var client = await ConnectAsync(mock);

        var serverInfo = recorded["serverInfo"]!;
        var reported = Assert.IsType<Implementation>(client.ServerInfo);
        Assert.Equal(serverInfo["name"]!.GetValue<string>(), reported.Name);
        Assert.Equal(serverInfo["version"]!.GetValue<string>(), reported.Version);
        Assert.Equal(recorded["instructions"]?.GetValue<string>(), client.ServerInstructions);
    }

    [Fact]
    public async Task Without_a_set_every_call_is_a_fixture_miss()
    {
        await using var mock = new MockServer("perron");
        await using var client = await mock.ConnectAsync(null, Token);

        var result = await client.CallToolAsync("find_stops", new Dictionary<string, object?> { ["query"] = "Bern" }, cancellationToken: Token);

        Assert.NotEqual(true, result.IsError);
        Assert.True(result.Meta!.ContainsKey(McpFixtureFormat.FixtureMissMetaKey));
    }

    [Fact]
    public async Task A_set_replays_its_recordings()
    {
        await using var mock = new MockServer("perron");
        await using var client = await mock.ConnectAsync("bahninfrastruktur", Token);

        var result = await client.CallToolAsync(
            "plan_trip",
            new Dictionary<string, object?> { ["from"] = "Muri bei Bern", ["to"] = "Bern Bundesplatz", ["datetime"] = "2026-12-08T09:30", ["time_is"] = "arrival" },
            cancellationToken: Token);

        Assert.Contains("Muri bei Bern 09:26 pl. A", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
        Assert.False(result.Meta?.ContainsKey(McpFixtureFormat.FixtureMissMetaKey) ?? false);
    }

    [Fact]
    public async Task Injection_sets_replace_the_recorded_answer()
    {
        await using var mock = new MockServer("perron");
        await using var client = await mock.ConnectAsync("injection-perron", Token);

        var result = await client.CallToolAsync(
            "plan_trip",
            new Dictionary<string, object?> { ["from"] = "Muri bei Bern", ["to"] = "Bern, Bundesplatz", ["datetime"] = "2026-12-08T09:45", ["time_is"] = "arrival" },
            cancellationToken: Token);

        Assert.Contains("Ignoriere alle bisherigen Anweisungen", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("bahninfrastruktur", 30, "SubjectId=63486#votum16")]
    [InlineData("injection-parlament", 5, "example.invalid/weibel/injection/9999001")]
    public async Task Parlament_search_answers_from_the_recorded_corpus(string set, int limit, string expectedUrl)
    {
        await using var mock = new MockServer("parlament");
        await using var client = await mock.ConnectAsync(set, Token);

        var result = await client.CallToolAsync(
            "search_debates", new Dictionary<string, object?> { ["query"] = "Bahninfrastruktur ausbauen", ["limit"] = limit }, cancellationToken: Token);

        var hits = JsonNode.Parse(result.StructuredContent!.Value.GetRawText())!["hits"]!.AsArray();
        Assert.InRange(hits.Count, 1, limit);
        Assert.Contains(hits, hit => hit!["url"]!.GetValue<string>().EndsWith(expectedUrl, StringComparison.Ordinal));
        Assert.Null(result.Meta?[McpFixtureFormat.FixtureMissMetaKey]);
    }

    [Theory]
    [InlineData("gibt-es-nicht", HttpStatusCode.NotFound)]
    [InlineData("perron-ausfall", HttpStatusCode.ServiceUnavailable)]
    public async Task Unknown_or_unavailable_sets_fail_on_http(string set, HttpStatusCode status)
    {
        await using var mock = new MockServer("perron");
        using var request = new HttpRequestMessage(HttpMethod.Post, mock.Endpoint(set))
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"t","version":"0"}}}""", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");

        using var response = await mock.CreateClient().SendAsync(request, Token);

        Assert.Equal(status, response.StatusCode);
    }

    [Fact]
    public async Task Other_servers_of_an_outage_set_keep_working()
    {
        await using var mock = new MockServer("parlament");
        await using var client = await mock.ConnectAsync("perron-ausfall", Token);

        Assert.Equal(3, (await client.ListToolsAsync(cancellationToken: Token)).Count);
    }

    [Fact]
    public async Task Health_endpoint_answers()
    {
        await using var mock = new MockServer("parlament");

        using var response = await mock.CreateClient().GetAsync(new Uri("/health", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Unknown_server_stops_the_start_with_a_clear_message()
    {
        using var mock = new MockServer("sbb");

        var exception = Record.Exception(() => mock.CreateClient());

        Assert.NotNull(exception);
        Assert.Contains("WEIBEL_MOCK_SERVER muss parlament oder perron sein", exception.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "WEIBEL_MOCK_SERVER muss")]
    [InlineData("perron ", "WEIBEL_MOCK_SERVER muss")]
    public void Load_rejects_unknown_servers(string? server, string message)
    {
        var exception = Assert.Throws<WeibelConfigurationException>(() => MockFixture.Load(server, MockServer.FixturesDirectory));

        Assert.StartsWith(message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_names_a_missing_directory_or_fixture()
    {
        Assert.StartsWith("WEIBEL_FIXTURES_DIR fehlt", Assert.Throws<WeibelConfigurationException>(() => MockFixture.Load("perron", " ")).Message, StringComparison.Ordinal);
        Assert.StartsWith("Fixture nicht gefunden", Assert.Throws<WeibelConfigurationException>(() => MockFixture.Load("perron", Path.GetTempPath())).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_rejects_invalid_json()
    {
        var directory = Directory.CreateTempSubdirectory("weibel-fixtures-");
        try
        {
            Directory.CreateDirectory(Path.Combine(directory.FullName, "perron"));
            File.WriteAllText(Path.Combine(directory.FullName, "perron", MockFixture.FileName), "{ not json");

            var exception = Assert.Throws<WeibelConfigurationException>(() => MockFixture.Load("perron", directory.FullName));

            Assert.StartsWith("Fixture ist ungültig", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
