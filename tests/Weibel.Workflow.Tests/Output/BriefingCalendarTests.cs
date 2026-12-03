using Ical.Net;

using Weibel.Agents.Travel;
using Weibel.Core.Requests;
using Weibel.Workflow.Output;

namespace Weibel.Workflow.Tests.Output;

/// <summary><c>anreise.ics</c> (AK-7.1): journey with walk and appointment in Europe/Zurich.</summary>
public class BriefingCalendarTests
{
    private static readonly BriefingRequest Request = new(
        new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.FromHours(1)), "Muri bei Bern", "Bern", "Ausbau Bahninfrastruktur", null, BriefingLanguage.De, 30, 10);

    private static readonly DateTimeOffset Stamp = new(2026, 12, 3, 19, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(int hour, int minute) => new(2026, 12, 8, hour, minute, 0, TimeSpan.FromHours(1));

    private static TravelConnection Tram(DateTimeOffset departure, DateTimeOffset arrival) => new(departure, arrival, "Muri bei Bern", "Bern", 0,
        [new TravelLeg("ride", "T 6", "Muri bei Bern", departure, "A", "Bern, Bahnhof", arrival, "C", null)]);

    private static readonly TravelPlan Travel = new(Tram(At(9, 16), At(9, 29)), Tram(At(9, 6), At(9, 19)), [], [], At(9, 30), []);

    private static Calendar Parse(string text) => Calendar.Load(text) ?? throw new InvalidOperationException("Kein Kalender.");

    [Fact]
    public void Journey_ends_after_the_walk_and_the_appointment_follows()
    {
        var text = BriefingCalendar.Render(Request, Travel, "20261203-190000-abcd", Stamp);

        Assert.Contains("BEGIN:VTIMEZONE\r\nTZID:Europe/Zurich", text, StringComparison.Ordinal);
        Assert.Contains("DTSTART;TZID=Europe/Zurich:20261208T091600", text, StringComparison.Ordinal);
        Assert.Contains("DTEND;TZID=Europe/Zurich:20261208T093900", text, StringComparison.Ordinal);
        Assert.Contains("DTSTART;TZID=Europe/Zurich:20261208T100000", text, StringComparison.Ordinal);
        Assert.Contains("DTEND;TZID=Europe/Zurich:20261208T110000", text, StringComparison.Ordinal);
        Assert.Contains("DTSTAMP:20261203T190000Z", text, StringComparison.Ordinal);

        var events = Parse(text).Events.OrderBy(e => e.Start!.Value).ToList();
        Assert.Equal(2, events.Count);
        var (journey, appointment) = (events[0], events[1]);
        Assert.Equal(("20261203-190000-abcd-anreise@weibel", "Anreise Bundeshaus ab Muri bei Bern", "Muri bei Bern"), (journey.Uid, journey.Summary, journey.Location));
        Assert.Equal(
            "T 6: Muri bei Bern 09:16 → Bern, Bahnhof 09:29\nDanach Fussweg zum Bundeshaus, rund 10 Minuten: Ankunft ca. 09:39.\nAlternative: ab 09:06, an 09:19",
            journey.Description);
        Assert.Equal(("20261203-190000-abcd-termin@weibel", "Termin Bundeshaus: Ausbau Bahninfrastruktur", "Bundeshaus, Bern"), (appointment.Uid, appointment.Summary, appointment.Location));
        Assert.Equal("Briefing: briefing.md (Lauf 20261203-190000-abcd)", appointment.Description);
    }

    [Fact]
    public void Without_a_recommended_connection_only_the_appointment_remains()
    {
        var text = BriefingCalendar.Render(Request with { BusinessNumber = "24.045" }, Travel with { Recommended = null }, "20261203-190000-abcd", Stamp);

        var appointment = Assert.Single(Parse(text).Events);
        Assert.Equal("Termin Bundeshaus: 24.045", appointment.Summary);
        Assert.Equal(1, BriefingCalendar.Render(Request, null, "20261203-190000-abcd", Stamp).Split("BEGIN:VEVENT").Length - 1);
    }

    [Fact]
    public void French_briefing_gets_french_entries()
    {
        var events = Parse(BriefingCalendar.Render(Request with { Language = BriefingLanguage.Fr }, Travel, "20261203-190000-abcd", Stamp)).Events;

        Assert.Contains(events, e => e.Summary == "Trajet vers le Palais fédéral depuis Muri bei Bern" && e.Description!.Contains("arrivée vers 09:39", StringComparison.Ordinal));
        Assert.Contains(events, e => e.Summary == "Rendez-vous au Palais fédéral: Ausbau Bahninfrastruktur" && e.Location == "Palais fédéral, Berne");
    }

    [Fact]
    public void Summer_time_is_kept_in_zurich_time()
    {
        var summer = Request with { Appointment = new DateTimeOffset(2027, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)) };

        var text = BriefingCalendar.Render(summer, null, "20261203-190000-abcd", Stamp);

        Assert.Contains("DTSTART;TZID=Europe/Zurich:20270601T100000", text, StringComparison.Ordinal);
        Assert.Contains("TZOFFSETTO:+0200", text, StringComparison.Ordinal);
    }
}
