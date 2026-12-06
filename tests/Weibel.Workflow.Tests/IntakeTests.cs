using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Workflow.Intake;

namespace Weibel.Workflow.Tests;

/// <summary>Intake without LLM against a fixed clock (AK-1.1, AK-1.2).</summary>
public class IntakeTests
{
    // Thursday, 3 December 2026, 09:00 in Zurich (winter time, UTC+1).
    private static readonly FixedTimeProvider Now = FixedTimeProvider.Parse("2026-12-03T09:00");

    private static readonly BriefingInput Valid = new()
    {
        Date = "2027-03-02",
        Time = "10:00",
        From = "Muri bei Bern",
        Topic = "Ausbau Bahninfrastruktur",
    };

    private static IntakeResult Validate(BriefingInput input, TimeProvider? clock = null, int walkMinutes = 10) =>
        new Intake.Intake(clock ?? Now, new WorkflowOptions { WalkMinutes = walkMinutes }).Validate(input);

    private static BriefingRequest Accept(BriefingInput input, TimeProvider? clock = null)
    {
        var result = Validate(input, clock);
        Assert.Empty(result.Errors);
        return Assert.IsType<BriefingRequest>(result.Request);
    }

    private static string Reject(BriefingInput input, TimeProvider? clock = null)
    {
        var result = Validate(input, clock);
        Assert.Null(result.Request);
        Assert.False(result.IsValid);
        return Assert.Single(result.Errors);
    }

    [Fact]
    public void Applies_the_defaults_of_ak_1_1()
    {
        var request = Accept(Valid);

        Assert.Equal(new DateTimeOffset(2027, 3, 2, 10, 0, 0, TimeSpan.FromHours(1)), request.Appointment);
        Assert.Equal("Muri bei Bern", request.From);
        Assert.Equal("Bern", request.To);
        Assert.Equal("Ausbau Bahninfrastruktur", request.Topic);
        Assert.Null(request.BusinessNumber);
        Assert.Equal(BriefingLanguage.De, request.Language);
        Assert.Equal(30, request.BufferMinutes);
        Assert.Equal(10, request.WalkMinutes);
        Assert.Equal(new DateTimeOffset(2027, 3, 2, 9, 30, 0, TimeSpan.FromHours(1)), request.ArriveBy);
        Assert.Equal("Ausbau Bahninfrastruktur", request.Subject);
    }

    [Fact]
    public void Takes_the_optional_values_and_normalizes_them()
    {
        var request = Accept(Valid with
        {
            From = "  Burgdorf  ",
            To = "Bern,   Bundesplatz",
            Topic = "  Bahn \t Ausbau ",
            Language = "FR",
            BufferMinutes = 45,
        });

        Assert.Equal("Burgdorf", request.From);
        Assert.Equal("Bern, Bundesplatz", request.To);
        Assert.Equal("Bahn Ausbau", request.Topic);
        Assert.Equal(BriefingLanguage.Fr, request.Language);
        Assert.Equal(45, request.BufferMinutes);
        Assert.Equal(request.Appointment.AddMinutes(-45), request.ArriveBy);
    }

    [Fact]
    public void Walk_minutes_come_from_the_configuration()
    {
        Assert.Equal(7, Validate(Valid, walkMinutes: 7).Request!.WalkMinutes);
    }

    [Fact]
    public void Business_number_takes_precedence_and_the_topic_refines()
    {
        var request = Accept(Valid with { BusinessNumber = " 24.012 " });

        Assert.Equal("24.012", request.BusinessNumber);
        Assert.Equal("Ausbau Bahninfrastruktur", request.Topic);
        Assert.Equal("24.012", request.Subject);
    }

    [Fact]
    public void Business_number_alone_is_enough()
    {
        Assert.Equal("23.4010", Accept(Valid with { Topic = null, BusinessNumber = "23.4010" }).Subject);
    }

    [Theory]
    [InlineData(null, "10:00", "Datum fehlt.")]
    [InlineData("2027-02-30", "10:00", "Datum '2027-02-30' ist ungültig: erwartet JJJJ-MM-TT, z. B. 2027-03-02.")]
    [InlineData("02.03.2027", "10:00", "Datum '02.03.2027' ist ungültig: erwartet JJJJ-MM-TT, z. B. 2027-03-02.")]
    [InlineData("2027-03-02", " ", "Uhrzeit fehlt.")]
    [InlineData("2027-03-02", "24:00", "Uhrzeit '24:00' ist ungültig: erwartet HH:MM, z. B. 10:00.")]
    [InlineData("2027-03-02", "10h", "Uhrzeit '10h' ist ungültig: erwartet HH:MM, z. B. 10:00.")]
    [InlineData("2027-03-28", "02:30", "Die Uhrzeit 02:30 gibt es am 2027-03-28 in der Schweiz nicht (Umstellung auf Sommerzeit).")]
    public void Invalid_date_or_time_is_rejected(string? date, string? time, string message)
    {
        Assert.Equal(message, Reject(Valid with { Date = date, Time = time }));
    }

    [Fact]
    public void Repeated_hour_in_october_is_the_first_occurrence()
    {
        var request = Accept(Valid with { Date = "2027-10-31", Time = "02:30" }, FixedTimeProvider.Parse("2027-01-04T08:00"));

        Assert.Equal(TimeSpan.FromHours(2), request.Appointment.Offset);
    }

    [Fact]
    public void Summer_time_appointments_carry_the_summer_offset()
    {
        Assert.Equal(TimeSpan.FromHours(2), Accept(Valid with { Date = "2027-06-15" }).Appointment.Offset);
    }

    [Theory]
    [InlineData("2026-12-03", "09:00", "Der Termin 03.12.2026 09:00 liegt in der Vergangenheit (jetzt: 03.12.2026 09:00).")]
    [InlineData("2026-12-02", "16:00", "Der Termin 02.12.2026 16:00 liegt in der Vergangenheit (jetzt: 03.12.2026 09:00).")]
    [InlineData("2027-12-03", "09:01", "Der Termin 03.12.2027 09:01 liegt mehr als 12 Monate in der Zukunft (spätestens 03.12.2027 09:00).")]
    public void Appointments_outside_the_window_are_rejected(string date, string time, string message)
    {
        Assert.Equal(message, Reject(Valid with { Date = date, Time = time }));
    }

    [Theory]
    [InlineData("2026-12-03", "09:01")]
    [InlineData("2027-12-03", "09:00")]
    public void The_window_includes_its_ends(string date, string time)
    {
        Accept(Valid with { Date = date, Time = time });
    }

    [Fact]
    public void The_clock_decides_what_is_past()
    {
        var scenario = Valid with { Date = "2026-12-08", Time = "10:00" };

        Accept(scenario, FixedTimeProvider.Parse("2026-12-01T08:00"));
        Assert.StartsWith("Der Termin 08.12.2026 10:00 liegt in der Vergangenheit", Reject(scenario, FixedTimeProvider.Parse("2026-12-09T08:00")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", "")]
    public void Topic_or_business_number_is_required(string? topic, string? businessNumber)
    {
        Assert.Equal("Thema oder Geschäftsnummer angeben.", Reject(Valid with { Topic = topic, BusinessNumber = businessNumber }));
    }

    [Theory]
    [InlineData("24.12")]
    [InlineData("24.01234")]
    [InlineData("2024.012")]
    [InlineData("24,012")]
    [InlineData("24.012a")]
    public void Unknown_business_number_format_is_rejected(string businessNumber)
    {
        Assert.Equal(
            $"Geschäftsnummer '{businessNumber}' hat ein unbekanntes Format: erwartet z. B. 24.012 oder 23.4010.",
            Reject(Valid with { BusinessNumber = businessNumber }));
    }

    [Theory]
    [InlineData("it")]
    [InlineData("deutsch")]
    public void Languages_other_than_de_and_fr_are_rejected(string language)
    {
        Assert.Equal($"Sprache '{language}' wird nicht unterstützt: de oder fr.", Reject(Valid with { Language = language }));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(181)]
    public void Buffer_outside_0_to_180_is_rejected(int buffer)
    {
        Assert.Equal($"Puffer {buffer} Minuten liegt ausserhalb von 0 bis 180 Minuten.", Reject(Valid with { BufferMinutes = buffer }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(180)]
    public void Buffer_limits_are_allowed(int buffer)
    {
        Assert.Equal(buffer, Accept(Valid with { BufferMinutes = buffer }).BufferMinutes);
    }

    [Fact]
    public void Origin_is_required()
    {
        Assert.Equal("Startort fehlt.", Reject(Valid with { From = "  " }));
    }

    [Theory]
    [InlineData("bern", null, "Startort und Zielhaltestelle sind gleich (Bern).")]
    [InlineData(" Bern ", "BERN", "Startort und Zielhaltestelle sind gleich (BERN).")]
    [InlineData("Zürich, HB", "zurich hb", "Startort und Zielhaltestelle sind gleich (zurich hb).")]
    public void Origin_equal_to_destination_is_rejected(string from, string? to, string message)
    {
        Assert.Equal(message, Reject(Valid with { From = from, To = to }));
    }

    [Fact]
    public void Reports_every_error_at_once()
    {
        var result = Validate(new BriefingInput { Date = "2027-13-01", Time = "10:00", Language = "en", BufferMinutes = 200 });

        Assert.Null(result.Request);
        Assert.Equal(
            [
                "Datum '2027-13-01' ist ungültig: erwartet JJJJ-MM-TT, z. B. 2027-03-02.",
                "Thema oder Geschäftsnummer angeben.",
                "Sprache 'en' wird nicht unterstützt: de oder fr.",
                "Puffer 200 Minuten liegt ausserhalb von 0 bis 180 Minuten.",
                "Startort fehlt.",
            ],
            result.Errors);
    }

    public static TheoryData<BriefingInput, IntakeField> ErrorsWithField() => new()
    {
        { Valid with { Date = null }, IntakeField.Date },
        { Valid with { Date = "02.03.2027" }, IntakeField.Date },
        { Valid with { Date = "2026-12-01" }, IntakeField.Date },
        { Valid with { Date = "2028-03-02" }, IntakeField.Date },
        { Valid with { Time = null }, IntakeField.Time },
        { Valid with { Time = "25:00" }, IntakeField.Time },
        { Valid with { Date = "2027-03-28", Time = "02:30" }, IntakeField.Time },
        { Valid with { From = " " }, IntakeField.From },
        { Valid with { From = "Bern" }, IntakeField.From },
        { Valid with { Topic = null }, IntakeField.Topic },
        { Valid with { BusinessNumber = "24-012" }, IntakeField.BusinessNumber },
        { Valid with { Language = "it" }, IntakeField.Language },
        { Valid with { BufferMinutes = 181 }, IntakeField.Buffer },
    };

    [Theory]
    [MemberData(nameof(ErrorsWithField))]
    public void Every_error_names_its_field(BriefingInput input, IntakeField field)
    {
        var result = Validate(input);

        var error = Assert.Single(result.FieldErrors);
        Assert.Equal(field, error.Field);
        Assert.Equal([error.Message], result.Errors);
    }

    [Fact]
    public void Scenario_requests_bind_from_json()
    {
        var input = System.Text.Json.JsonSerializer.Deserialize<BriefingInput>(
            """{ "date": "2027-03-02", "time": "10:00", "from": "Burgdorf", "business_number": "24.012", "language": "fr", "buffer_min": 20 }""");

        var request = Accept(input!);

        Assert.Equal("24.012", request.BusinessNumber);
        Assert.Equal(BriefingLanguage.Fr, request.Language);
        Assert.Equal(20, request.BufferMinutes);
    }
}
