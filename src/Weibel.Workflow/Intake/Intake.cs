using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Weibel.Core.Configuration;
using Weibel.Core.Requests;

namespace Weibel.Workflow.Intake;

/// <summary>The input field an intake error belongs to, so that a form can show the message next to it.</summary>
public enum IntakeField
{
    Date,
    Time,
    From,
    To,
    Topic,
    BusinessNumber,
    Language,
    Buffer,
}

/// <summary>One reason to reject a request, with the field it belongs to.</summary>
public sealed record IntakeError(IntakeField Field, string Message);

/// <summary>Result of the intake: the checked request, or every reason to reject it.</summary>
public sealed record IntakeResult(BriefingRequest? Request, IReadOnlyList<IntakeError> FieldErrors)
{
    public bool IsValid => Request is not null;

    /// <summary>The messages in the order they were found, without fields (CLI, evals).</summary>
    public IReadOnlyList<string> Errors { get; } = [.. FieldErrors.Select(error => error.Message)];
}

/// <summary>
/// First step of every run (plan.md, section 5): checks and normalizes the request without an LLM against an injectable
/// clock (AK-1.1, AK-1.2). Reports every error at once, in German, for the user.
/// </summary>
public sealed partial class Intake(TimeProvider clock, WorkflowOptions options)
{
    public const int MaxMonthsAhead = 12;

    public IntakeResult Validate(BriefingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<IntakeError>();

        var appointment = Appointment(input.Date, input.Time, errors);
        if (appointment is { } start)
        {
            var now = SwissTime.Now(clock);
            var latest = now.AddMonths(MaxMonthsAhead);
            if (start <= now)
            {
                errors.Add(new(IntakeField.Date, $"Der Termin {SwissTime.Format(start)} liegt in der Vergangenheit (jetzt: {SwissTime.Format(now)})."));
            }
            else if (start > latest)
            {
                errors.Add(new(IntakeField.Date, $"Der Termin {SwissTime.Format(start)} liegt mehr als {MaxMonthsAhead} Monate in der Zukunft (spätestens {SwissTime.Format(latest)})."));
            }
        }

        var topic = Clean(input.Topic);
        var businessNumber = Clean(input.BusinessNumber);
        if (topic is null && businessNumber is null)
        {
            errors.Add(new(IntakeField.Topic, "Thema oder Geschäftsnummer angeben."));
        }

        if (businessNumber is not null && !BusinessNumberFormat().IsMatch(businessNumber))
        {
            errors.Add(new(IntakeField.BusinessNumber, $"Geschäftsnummer '{businessNumber}' hat ein unbekanntes Format: erwartet z. B. 24.012 oder 23.4010."));
        }

        var language = Language(input.Language, errors);

        var buffer = input.BufferMinutes ?? BriefingRequest.DefaultBufferMinutes;
        if (buffer is < 0 or > BriefingRequest.MaxBufferMinutes)
        {
            errors.Add(new(IntakeField.Buffer, $"Puffer {buffer} Minuten liegt ausserhalb von 0 bis {BriefingRequest.MaxBufferMinutes} Minuten."));
        }

        var from = Clean(input.From);
        var to = Clean(input.To) ?? BriefingRequest.DefaultDestination;
        if (from is null)
        {
            errors.Add(new(IntakeField.From, "Startort fehlt."));
        }
        else if (PlaceKey(from) == PlaceKey(to))
        {
            errors.Add(new(IntakeField.From, $"Startort und Zielhaltestelle sind gleich ({to})."));
        }

        return errors.Count > 0
            ? new IntakeResult(null, errors)
            : new IntakeResult(new BriefingRequest(appointment!.Value, from!, to, topic, businessNumber, language, buffer, options.WalkMinutes), []);
    }

    private static DateTimeOffset? Appointment(string? dateText, string? timeText, List<IntakeError> errors)
    {
        DateOnly? date = null;
        TimeOnly? time = null;

        if (Clean(dateText) is not { } dateValue)
        {
            errors.Add(new(IntakeField.Date, "Datum fehlt."));
        }
        else if (DateOnly.TryParseExact(dateValue, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            date = parsedDate;
        }
        else
        {
            errors.Add(new(IntakeField.Date, $"Datum '{dateValue}' ist ungültig: erwartet JJJJ-MM-TT, z. B. 2027-03-02."));
        }

        if (Clean(timeText) is not { } timeValue)
        {
            errors.Add(new(IntakeField.Time, "Uhrzeit fehlt."));
        }
        else if (TimeOnly.TryParseExact(timeValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTime))
        {
            time = parsedTime;
        }
        else
        {
            errors.Add(new(IntakeField.Time, $"Uhrzeit '{timeValue}' ist ungültig: erwartet HH:MM, z. B. 10:00."));
        }

        if (date is null || time is null)
        {
            return null;
        }

        if (!SwissTime.TryCreate(date.Value, time.Value, out var appointment))
        {
            errors.Add(new(IntakeField.Time, $"Die Uhrzeit {time.Value:HH\\:mm} gibt es am {date.Value:yyyy-MM-dd} in der Schweiz nicht (Umstellung auf Sommerzeit)."));
            return null;
        }

        return appointment;
    }

    private static BriefingLanguage Language(string? text, List<IntakeError> errors)
    {
        switch (Clean(text)?.ToLowerInvariant())
        {
            case null or "de":
                return BriefingLanguage.De;
            case "fr":
                return BriefingLanguage.Fr;
            default:
                errors.Add(new(IntakeField.Language, $"Sprache '{Clean(text)}' wird nicht unterstützt: de oder fr."));
                return BriefingLanguage.De;
        }
    }

    /// <summary>Trimmed, inner whitespace collapsed; null when empty.</summary>
    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Whitespace().Replace(text.Trim(), " ");

    /// <summary>Comparison key for places: case, accents, punctuation and spacing ignored («Zürich HB» = «zurich, hb»).</summary>
    private static string PlaceKey(string place)
    {
        var decomposed = place.Normalize(NormalizationForm.FormD);
        var letters = decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        return Whitespace().Replace(new string([.. letters]), " ").Trim();
    }

    [GeneratedRegex(@"^\d{2}\.\d{3,4}\z")]
    private static partial Regex BusinessNumberFormat();

    /// <summary>Whether a text is a business number in the format the intake accepts (e.g. 24.012 or 23.4010).</summary>
    public static bool IsBusinessNumber(string value) => BusinessNumberFormat().IsMatch(value);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
