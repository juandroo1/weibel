using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

using Weibel.Core;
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

    private static async Task<McpClient> ConnectAsync(MockServer mock)
    {
        var http = mock.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            null,
            true);
        return await McpClient.CreateAsync(transport, cancellationToken: Token);
    }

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
    public async Task Tool_calls_return_a_tool_error_until_replay_exists()
    {
        await using var mock = new MockServer("perron");
        await using var client = await ConnectAsync(mock);

        var result = await client.CallToolAsync("find_stops", new Dictionary<string, object?> { ["query"] = "Bern" }, cancellationToken: Token);

        Assert.True(result.IsError);
        Assert.Contains("keine Aufzeichnung", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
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
