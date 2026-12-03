using System.Text.Json;

using ModelContextProtocol;

using Weibel.Core;
using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Mocks;

/// <summary>
/// Recorded identity and tool list of a real MCP server (<c>tests/fixtures/&lt;server&gt;/server.json</c>).
/// The mock serves them unchanged, so agents see the same schemas as with the real server (plan.md, section 3).
/// </summary>
public static class MockFixture
{
    public const string ServerVariable = "WEIBEL_MOCK_SERVER";
    public const string FixturesDirectoryVariable = "WEIBEL_FIXTURES_DIR";
    public const string FileName = McpFixtureFormat.ServerFileName;

    public static readonly IReadOnlyList<string> KnownServers = ["parlament", "perron"];

    /// <exception cref="WeibelConfigurationException">Server unknown, directory or fixture missing or invalid.</exception>
    public static McpServerSnapshot Load(string? server, string? fixturesDirectory)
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
            return JsonSerializer.Deserialize<McpServerSnapshot>(File.ReadAllText(path), McpJsonUtilities.DefaultOptions)
                ?? throw new WeibelConfigurationException($"Fixture ist leer: {path}");
        }
        catch (JsonException exception)
        {
            throw new WeibelConfigurationException($"Fixture ist ungültig: {path} ({exception.Message})");
        }
    }
}
