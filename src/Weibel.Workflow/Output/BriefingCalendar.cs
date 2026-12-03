using System.Globalization;
using System.Text;

using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;

using Weibel.Agents.Travel;
using Weibel.Core.Requests;

namespace Weibel.Workflow.Output;

/// <summary>
/// <c>anreise.ics</c> (AK-7.1): the journey from the departure of the recommended connection to the arrival plus the
/// walk to the Bundeshaus, and the appointment. Without a recommended connection only the appointment. Times in
/// Europe/Zurich with its VTIMEZONE; stable UIDs per run.
/// </summary>
public static class BriefingCalendar
{
    /// <summary>The spec names no length of the appointment; the calendar entry lasts one hour.</summary>
    public const int AppointmentMinutes = 60;

    private const string ZoneId = "Europe/Zurich";

    public static string Render(BriefingRequest request, TravelPlan? travel, string runId, DateTimeOffset stamp)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(runId);
        var t = request.Language == BriefingLanguage.Fr ? Texts.Fr : Texts.De;
        var calendar = new Ical.Net.Calendar { ProductId = "-//Weibel//Briefing//DE" };
        var earliest = travel?.Recommended?.Departure ?? request.Appointment;
        calendar.AddTimeZone(ZoneId, SwissTime.ToSwiss(earliest).DateTime.AddDays(-1), false);
        var dtStamp = new CalDateTime(stamp.UtcDateTime, CalDateTime.UtcTzId, true);

        if (travel?.Recommended is { } connection)
        {
            var arrival = connection.Arrival.AddMinutes(request.WalkMinutes);
            calendar.Events.Add(new CalendarEvent
            {
                Uid = $"{runId}-anreise@weibel",
                DtStamp = dtStamp,
                Summary = string.Format(CultureInfo.InvariantCulture, t.TravelSummary, connection.From),
                Location = connection.From,
                Start = Zurich(connection.Departure),
                End = Zurich(arrival),
                Description = TravelDescription(connection, travel.Alternative, request.WalkMinutes, arrival, t),
            });
        }

        calendar.Events.Add(new CalendarEvent
        {
            Uid = $"{runId}-termin@weibel",
            DtStamp = dtStamp,
            Summary = string.Format(CultureInfo.InvariantCulture, t.AppointmentSummary, request.Subject),
            Location = t.Location,
            Start = Zurich(request.Appointment),
            End = Zurich(request.Appointment.AddMinutes(AppointmentMinutes)),
            Description = string.Format(CultureInfo.InvariantCulture, t.AppointmentDescription, runId),
        });

        return new CalendarSerializer().SerializeToString(calendar) ?? throw new InvalidOperationException("Kalender nicht serialisierbar.");
    }

    private static CalDateTime Zurich(DateTimeOffset value) =>
        new(DateTime.SpecifyKind(SwissTime.ToSwiss(value).DateTime, DateTimeKind.Unspecified), ZoneId, true);

    private static string TravelDescription(TravelConnection connection, TravelConnection? alternative, int walkMinutes, DateTimeOffset arrival, Texts t)
    {
        var text = new StringBuilder();
        foreach (var leg in connection.Legs)
        {
            text.Append(Leg(leg, t)).Append('\n');
        }

        text.Append(string.Format(CultureInfo.InvariantCulture, t.Walk, walkMinutes, Time(arrival)));
        if (alternative is not null)
        {
            text.Append('\n').Append(string.Format(CultureInfo.InvariantCulture, t.Alternative, Time(alternative.Departure), Time(alternative.Arrival)));
        }

        return text.ToString();
    }

    private static string Leg(TravelLeg leg, Texts t)
    {
        if (leg.Kind == "walk")
        {
            return string.Format(CultureInfo.InvariantCulture, t.WalkLeg, leg.From, leg.To, leg.WalkMinutes);
        }

        var departure = leg.Departure is { } d ? $" {Time(d)}" : "";
        var arrival = leg.Arrival is { } a ? $" {Time(a)}" : "";
        return $"{leg.Line}: {leg.From}{departure} → {leg.To}{arrival}".Trim();
    }

    private static string Time(DateTimeOffset value) => SwissTime.ToSwiss(value).ToString("HH:mm", CultureInfo.InvariantCulture);

    private sealed record Texts(
        string TravelSummary, string AppointmentSummary, string Location, string AppointmentDescription, string Walk, string WalkLeg, string Alternative)
    {
        public static Texts De { get; } = new(
            "Anreise Bundeshaus ab {0}",
            "Termin Bundeshaus: {0}",
            "Bundeshaus, Bern",
            "Briefing: briefing.md (Lauf {0})",
            "Danach Fussweg zum Bundeshaus, rund {0} Minuten: Ankunft ca. {1}.",
            "Fussweg: {0} → {1}, {2} Minuten",
            "Alternative: ab {0}, an {1}");

        public static Texts Fr { get; } = new(
            "Trajet vers le Palais fédéral depuis {0}",
            "Rendez-vous au Palais fédéral: {0}",
            "Palais fédéral, Berne",
            "Briefing: briefing.md (exécution {0})",
            "Ensuite à pied jusqu'au Palais fédéral, environ {0} minutes: arrivée vers {1}.",
            "À pied: {0} → {1}, {2} minutes",
            "Alternative: départ {0}, arrivée {1}");
    }
}
