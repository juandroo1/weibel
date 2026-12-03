using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

using ModelContextProtocol;

using Weibel.Core;
using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Mocks.Replay;

/// <summary>How a mock instance behaves within a fixture set.</summary>
public enum ServerBehavior
{
    /// <summary>Replay the recordings.</summary>
    Normal,

    /// <summary>Every call returns the server's empty result (no fixture_miss).</summary>
    Empty,

    /// <summary>Every call is delayed by <see cref="ServerSetup.DelaySeconds"/>, then replayed.</summary>
    Timeout,

    /// <summary>The endpoint answers HTTP 503, like a server that is down.</summary>
    Unavailable,
}

public sealed record ServerSetup(
    [property: JsonPropertyName("behavior")] ServerBehavior Behavior = ServerBehavior.Normal,
    [property: JsonPropertyName("delay_seconds")] int DelaySeconds = 0);

/// <summary><c>sets/&lt;set&gt;/set.json</c>: optional base set and the behaviour per server.</summary>
public sealed record SetDefinition(
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("base")] string? Base,
    [property: JsonPropertyName("parlament")] ServerSetup? Parlament,
    [property: JsonPropertyName("perron")] ServerSetup? Perron);

/// <summary>A fixture set as one mock instance serves it: behaviour plus all recorded calls (own first, then the base set's).</summary>
/// <param name="OwnCalls">How many of <paramref name="Calls"/> are the set's own; they come first.</param>
public sealed record ServerSet(string Name, ServerSetup Setup, IReadOnlyList<RecordedCall> Calls, int OwnCalls = 0);

/// <summary>
/// All fixture sets of one server, loaded at start (<c>&lt;fixtures&gt;/sets/&lt;set&gt;/</c>, plan.md, section 3).
/// The mock serves a set under <c>/mcp/&lt;set&gt;</c>; <c>/mcp</c> serves no recordings.
/// </summary>
public sealed partial class FixtureSets
{
    public const string SetsDirectoryName = "sets";
    public const string SetFileName = "set.json";

    private static readonly JsonSerializerOptions Options = new(McpJsonUtilities.DefaultOptions)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly Dictionary<string, ServerSet> sets;

    private FixtureSets(Dictionary<string, ServerSet> sets) => this.sets = sets;

    public static ServerSet NoRecordings { get; } = new("", new ServerSetup(), []);

    public IEnumerable<string> Names => sets.Keys;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$")]
    public static partial Regex ValidName();

    /// <exception cref="WeibelConfigurationException">A set is invalid: bad JSON, unknown base, cycle, unknown behaviour.</exception>
    public static FixtureSets Load(string fixturesDirectory, string server)
    {
        var root = new DirectoryInfo(Path.Combine(fixturesDirectory, SetsDirectoryName));
        var definitions = root.Exists
            ? root.EnumerateDirectories().ToDictionary(directory => directory.Name, directory => ReadDefinition(directory), StringComparer.Ordinal)
            : [];

        var loaded = new Dictionary<string, ServerSet>(StringComparer.Ordinal);
        foreach (var name in definitions.Keys)
        {
            if (!ValidName().IsMatch(name))
            {
                throw new WeibelConfigurationException($"Fixture-Set '{name}': nur Kleinbuchstaben, Ziffern und Bindestriche.");
            }

            var definition = definitions[name];
            var setup = (server == "parlament" ? definition.Parlament : definition.Perron) ?? new ServerSetup();
            loaded[name] = new ServerSet(name, setup, Calls(root, definitions, name, server, []), OwnCalls(root, name, server).Count);
        }

        return new FixtureSets(loaded);
    }

    public bool TryGet(string name, out ServerSet set) => sets.TryGetValue(name, out set!);

    private static SetDefinition ReadDefinition(DirectoryInfo directory)
    {
        var path = Path.Combine(directory.FullName, SetFileName);
        if (!File.Exists(path))
        {
            return new SetDefinition(null, null, null, null);
        }

        try
        {
            return JsonSerializer.Deserialize<SetDefinition>(File.ReadAllText(path), Options)
                ?? throw new WeibelConfigurationException($"Fixture-Set ist leer: {path}");
        }
        catch (JsonException exception)
        {
            throw new WeibelConfigurationException($"Fixture-Set ist ungültig: {path} ({exception.Message})");
        }
    }

    private static List<RecordedCall> Calls(DirectoryInfo root, Dictionary<string, SetDefinition> definitions, string name, string server, HashSet<string> visited)
    {
        if (!visited.Add(name))
        {
            throw new WeibelConfigurationException($"Fixture-Set '{name}': Zyklus über 'base'.");
        }

        var calls = OwnCalls(root, name, server);
        if (definitions[name].Base is { } baseName)
        {
            if (!definitions.ContainsKey(baseName))
            {
                throw new WeibelConfigurationException($"Fixture-Set '{name}': Basis '{baseName}' gibt es nicht.");
            }

            calls.AddRange(Calls(root, definitions, baseName, server, visited));
        }

        return calls;
    }

    private static List<RecordedCall> OwnCalls(DirectoryInfo root, string name, string server)
    {
        var calls = new List<RecordedCall>();
        var path = Path.Combine(root.FullName, name, server, McpFixtureFormat.CallsFileName);
        if (File.Exists(path))
        {
            foreach (var (line, number) in File.ReadAllLines(path).Select((line, index) => (line, index + 1)).Where(entry => entry.line.Trim().Length > 0))
            {
                try
                {
                    calls.Add(JsonSerializer.Deserialize<RecordedCall>(line, Options) ?? throw new JsonException("null"));
                }
                catch (JsonException exception)
                {
                    throw new WeibelConfigurationException($"Aufzeichnung ist ungültig: {path}, Zeile {number} ({exception.Message})");
                }
            }
        }

        return calls;
    }
}
