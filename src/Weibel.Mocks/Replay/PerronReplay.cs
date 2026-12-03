using System.Globalization;
using System.Text.Json.Nodes;

using ModelContextProtocol.Protocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Mocks.Replay;

/// <summary>
/// Perron from recordings: first the exact normalized arguments; otherwise for <c>plan_trip</c> and <c>get_departures</c>
/// the same stops and <c>time_is</c> with the nearest recorded time (± 60 minutes); <c>find_stops</c> by normalized name.
/// </summary>
public sealed class PerronReplay(IReadOnlyList<RecordedCall> calls) : IReplay
{
    public static readonly TimeSpan MaximumTimeDistance = TimeSpan.FromMinutes(60);

    // Texts of the real server (Perron.Mcp, CompactRenderer and ToolText.SourceLine).
    private const string SourceLine = "Fahrplandaten: opentransportdata.swiss";

    public CallToolResult Call(string tool, JsonObject arguments, bool empty)
    {
        var none = tool switch
        {
            "find_stops" => "No stops found.",
            "plan_trip" => "No connections found.",
            "get_departures" => "Nothing found.",
            _ => null,
        };
        if (none is null)
        {
            return Replays.Text($"Unknown tool: {tool}", isError: true);
        }

        var emptyResult = Replays.Text($"{none}\n{SourceLine}");
        if (empty)
        {
            return emptyResult;
        }

        var recorded = calls.Where(call => call.Tool == tool).ToList();
        var normalized = Normalize.Arguments(arguments);
        var match = recorded.FirstOrDefault(call => JsonNode.DeepEquals(Normalize.Arguments(call.Arguments), normalized))
            ?? tool switch
            {
                "find_stops" => recorded.FirstOrDefault(call =>
                    Normalize.String(normalized, "query") is { Length: > 0 } query && Normalize.String(Normalize.Arguments(call.Arguments), "query") == query),
                "plan_trip" => Nearest(recorded, normalized, "from", "to", "via", "time_is"),
                _ => Nearest(recorded, normalized, "stop", "type"),
            };

        return match is not null
            ? Replays.Copy(match.Result)
            : Replays.Miss(emptyResult, $"{tool}: keine Aufzeichnung für {arguments.ToJsonString()}");
    }

    /// <summary>Same values for <paramref name="keys"/>, recorded time at most 60 minutes away; the nearest wins.</summary>
    private static RecordedCall? Nearest(List<RecordedCall> recorded, JsonObject normalized, params string[] keys)
    {
        var wanted = Time(normalized);
        return recorded
            .Select(call => (Call: call, Arguments: Normalize.Arguments(call.Arguments)))
            .Where(entry => keys.All(key => JsonNode.DeepEquals(Key(entry.Arguments, key), Key(normalized, key))))
            .Select(entry => (entry.Call, Distance: Distance(Time(entry.Arguments), wanted)))
            .Where(entry => entry.Distance <= MaximumTimeDistance)
            .OrderBy(entry => entry.Distance)
            .Select(entry => entry.Call)
            .FirstOrDefault();
    }

    /// <summary>Defaults of the real server, so an omitted argument matches the recorded default.</summary>
    private static JsonNode? Key(JsonObject arguments, string key) => arguments[key] ?? key switch
    {
        "via" => new JsonArray(),
        "time_is" => JsonValue.Create("departure"),
        _ => null,
    };

    // Normalization turns "2026-12-08T09:45" into "2026 12 08t09 45"; read the digits back.
    private static DateTime? Time(JsonObject normalized)
    {
        var digits = new string([.. (Normalize.String(normalized, "datetime") ?? "").Where(char.IsDigit)]);
        return digits.Length >= 12 && DateTime.TryParseExact(digits[..12], "yyyyMMddHHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;
    }

    private static TimeSpan Distance(DateTime? recorded, DateTime? wanted) => (recorded, wanted) switch
    {
        (null, null) => TimeSpan.Zero,
        ({ } a, { } b) => (a - b).Duration(),
        _ => TimeSpan.MaxValue,
    };
}
