using System.Globalization;
using System.Text.RegularExpressions;

namespace Weibel.Core.Requests;

/// <summary>A clock that always shows the same time: the fixed clock of a scenario (plan.md, section 8) and of tests.</summary>
public sealed partial class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; } = now;

    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();

    public override TimeZoneInfo LocalTimeZone => SwissTime.Zone;

    /// <summary>
    /// ISO 8601 as in the scenario field <c>now</c>: with offset (<c>2026-12-01T08:00+01:00</c>, <c>…Z</c>) or without,
    /// then as local time in Zurich (<c>2026-12-01T08:00</c>).
    /// </summary>
    /// <exception cref="FormatException">Not an ISO 8601 date and time, or a time that does not exist in Zurich.</exception>
    public static FixedTimeProvider Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var text = value.Trim();
        var match = Iso().Match(text);
        if (match.Success
            && DateTime.TryParseExact(match.Groups["local"].Value, ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            var offset = match.Groups["offset"].Value;
            if (offset.Length > 0)
            {
                var span = offset == "Z" ? TimeSpan.Zero : TimeSpan.ParseExact(offset[1..], @"hh\:mm", CultureInfo.InvariantCulture);
                return new FixedTimeProvider(new DateTimeOffset(local, offset.StartsWith('-') ? -span : span));
            }

            if (SwissTime.TryCreate(DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local), out var swiss))
            {
                return new FixedTimeProvider(swiss);
            }
        }

        throw new FormatException($"'{value}' ist keine Zeit im Format ISO 8601 (z. B. 2026-12-01T08:00 oder 2026-12-01T08:00+01:00).");
    }

    [GeneratedRegex(@"^(?<local>\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2})?)(?<offset>Z|[+-]\d{2}:\d{2})?\z")]
    private static partial Regex Iso();
}
