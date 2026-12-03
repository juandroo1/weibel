using System.Globalization;
using System.Text.RegularExpressions;

using Weibel.Core.Requests;

namespace Weibel.Core.Travel;

/// <summary>A connection as Perron's summary line states it (times in Europe/Zurich).</summary>
public sealed record PerronConnection(int Number, DateTimeOffset Departure, DateTimeOffset Arrival, int Transfers);

/// <summary>The connections of one <c>plan_trip</c> result, with the route of its header line.</summary>
public sealed record PerronTrips(string From, string To, IReadOnlyList<PerronConnection> Connections);

/// <summary>
/// Reads the summary lines of Perron's compact result format (Perron, <c>ConnectionFormat</c>):
/// <c>1) Tue 08.12.2026 09:06 → 09:21 | 15 min | 0 transfers</c>; a time on a later day reads
/// <c>Wed 09.12. 00:12</c>. Legs are not read. Lines it cannot read are skipped.
/// </summary>
public static partial class PerronConnections
{
    public static PerronTrips? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var header = lines.Select(line => Header().Match(line)).FirstOrDefault(match => match.Success);
        if (header is null)
        {
            return null;
        }

        var connections = new List<PerronConnection>();
        foreach (var line in lines)
        {
            var match = Summary().Match(line);
            if (!match.Success || !DateOnly.TryParseExact(match.Groups["day"].Value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                continue;
            }

            if (Time(match.Groups["dep"].Value, day) is { } departure && Time(match.Groups["arr"].Value, day) is { } arrival)
            {
                connections.Add(new PerronConnection(
                    int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture), departure, arrival, int.Parse(match.Groups["transfers"].Value, CultureInfo.InvariantCulture)));
            }
        }

        return new PerronTrips(header.Groups["from"].Value, header.Groups["to"].Value, connections);
    }

    /// <summary>"09:06" on the connection's day, or "Wed 09.12. 00:12" on a later day (year rolls over after December).</summary>
    private static DateTimeOffset? Time(string text, DateOnly day)
    {
        var match = TimeOnDay().Match(text);
        if (!match.Success || !TimeOnly.TryParseExact(match.Groups["time"].Value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return null;
        }

        var date = day;
        if (match.Groups["date"].Success)
        {
            var parts = match.Groups["date"].Value.Split('.');
            var (dayOfMonth, month) = (int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
            var year = month < day.Month ? day.Year + 1 : day.Year;
            if (!DateOnly.TryParseExact($"{dayOfMonth:00}.{month:00}.{year}", "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            {
                return null;
            }
        }

        return SwissTime.TryCreate(date, time, out var value) ? value : null;
    }

    [GeneratedRegex(@"^Connections (?<from>.+?) → (?<to>.+?)(?: via .+?)?, (?:arriving by|leaving after|leaving now)")]
    private static partial Regex Header();

    [GeneratedRegex(@"^(?<n>\d+)\) \w{3} (?<day>\d{2}\.\d{2}\.\d{4}) (?<dep>(?:\w{3} \d{2}\.\d{2}\. )?\d{2}:\d{2}) → (?<arr>(?:\w{3} \d{2}\.\d{2}\. )?\d{2}:\d{2}) \| [^|]+ \| (?<transfers>\d+) transfers?\s*$")]
    private static partial Regex Summary();

    [GeneratedRegex(@"^(?:\w{3} (?<date>\d{2}\.\d{2})\. )?(?<time>\d{2}:\d{2})$")]
    private static partial Regex TimeOnDay();
}
