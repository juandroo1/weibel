using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Tests.Shared;

/// <summary>A temporary fixtures directory with the recorded tool lists and sets written by a test.</summary>
internal sealed class FixtureDirectory : IDisposable
{
    public FixtureDirectory()
    {
        Root = Directory.CreateTempSubdirectory("weibel-fixtures-");
        foreach (var server in (string[])["parlament", "perron"])
        {
            Directory.CreateDirectory(System.IO.Path.Combine(Root.FullName, server));
            File.Copy(
                System.IO.Path.Combine(MockServer.FixturesDirectory, server, McpFixtureFormat.ServerFileName),
                System.IO.Path.Combine(Root.FullName, server, McpFixtureFormat.ServerFileName));
        }
    }

    public DirectoryInfo Root { get; }

    public string Path(params string[] parts) => System.IO.Path.Combine([Root.FullName, .. parts]);

    public FixtureDirectory Set(string name, JsonObject? definition = null, string? server = null, params RecordedCall[] calls)
    {
        Directory.CreateDirectory(Path("sets", name));
        if (definition is not null)
        {
            File.WriteAllText(Path("sets", name, "set.json"), definition.ToJsonString());
        }

        if (server is not null)
        {
            Directory.CreateDirectory(Path("sets", name, server));
            File.AppendAllLines(
                Path("sets", name, server, McpFixtureFormat.CallsFileName),
                calls.Select(call => JsonSerializer.Serialize(call, new JsonSerializerOptions(McpJsonUtilities.DefaultOptions) { WriteIndented = false })));
        }

        return this;
    }

    public void Dispose() => Root.Delete(recursive: true);
}
