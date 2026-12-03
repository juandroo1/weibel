using System.Globalization;

namespace Weibel.Core.Requests;

/// <summary>Times in Weibel are always Europe/Zurich (CLAUDE.md, code conventions).</summary>
public static class SwissTime
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    /// <summary>The current time of the clock in Zurich.</summary>
    public static DateTimeOffset Now(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Zone);
    }

    /// <summary>
    /// A local date and time in Zurich. False in the gap of the switch to summer time (e.g. 02:30 on the last Sunday
    /// in March); in the repeated hour in October the first occurrence (summer time) applies.
    /// </summary>
    public static bool TryCreate(DateOnly date, TimeOnly time, out DateTimeOffset value)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (Zone.IsInvalidTime(local))
        {
            value = default;
            return false;
        }

        var offset = Zone.IsAmbiguousTime(local) ? Zone.GetAmbiguousTimeOffsets(local).Max() : Zone.GetUtcOffset(local);
        value = new DateTimeOffset(local, offset);
        return true;
    }

    /// <summary>The same instant as local time in Zurich.</summary>
    public static DateTimeOffset ToSwiss(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Zone);

    /// <summary>Display format for messages: 02.03.2027 10:00.</summary>
    public static string Format(DateTimeOffset value) =>
        ToSwiss(value).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
}
