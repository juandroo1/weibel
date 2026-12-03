using System.Text.Json;
using System.Text.Json.Serialization;

using ModelContextProtocol;
using ModelContextProtocol.Protocol;

using Weibel.Core;

namespace Weibel.Mocks;

/// <summary>
/// Recorded identity and tool list of a real MCP server (<c>tests/fixtures/&lt;server&gt;/server.json</c>).
/// The mock serves them unchanged, so agents see the same schemas as with the real server (plan.md, section 3).
/// </summary>
public sealed class MockFixture
{
    public const string ServerVariable = "WEIBEL_MOCK_SERVER";
    public const string FixturesDirectoryVariable = "WEIBEL_FIXTURES_DIR";
    public const string FileName = "server.json";

    public static readonly IReadOnlyList<string> KnownServers = ["parlament", "perron"];

    [JsonPropertyName("serverInfo")]
    public required Implementation ServerInfo { get; init; }

    [JsonPropertyName("instructions")]
    public string? Instructions { get; init; }

    [JsonPropertyName("tools")]
    public required IList<Tool> Tools { get; init; }

    /// <exception cref="WeibelConfigurationException">Server unknown, directory or fixture missing or invalid.</exception>
    public static MockFixture Load(string? server, string? fixturesDirectory)
    {
        if (string.IsNullOrWhiteSpace(server) || !KnownServers.Contains(server, StringComparer.Ordinal))
        {
            throw new WeibelConfigurationException(
                $"{ServerVariable} muss {string.Join(" oder ", KnownServers)} sein, nicht '{server}'.");
        }

        if (string.IsNullOrWhiteSpace(fixturesDirectory))
        {
            throw new WeibelConfigurationException($"{FixturesDirectoryVariable} fehlt (Verzeichnis mit den Fixtures).");
        }

        var path = Path.Combine(fixturesDirectory, server, FileName);
        if (!File.Exists(path))
        {
            throw new WeibelConfigurationException($"Fixture nicht gefunden: {path}");
        }

        try
        {
            return JsonSerializer.Deserialize<MockFixture>(File.ReadAllText(path), McpJsonUtilities.DefaultOptions)
                ?? throw new WeibelConfigurationException($"Fixture ist leer: {path}");
        }
        catch (JsonException exception)
        {
            throw new WeibelConfigurationException($"Fixture ist ungültig: {path} ({exception.Message})");
        }
    }
}
