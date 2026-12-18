using System.Globalization;
using System.Text.RegularExpressions;

using Weibel.Core.Requests;
using Weibel.Workflow.Intake;

namespace Weibel.Web.Forms;

/// <summary>What the field «Thema oder Geschäftsnummer» holds (spec 003, AK-3.4).</summary>
public enum SubjectKind
{
    Empty,
    Topic,
    BusinessNumber,

    /// <summary>Only digits and dots, but not in the format of a business number (e.g. 1234, 24.12).</summary>
    Malformed,
}

/// <summary>
/// Inputs of the form «Neues Briefing» (spec 002, AK-1.1; spec 003, AK-3.4) as the browser sends them: date
/// <c>yyyy-MM-dd</c>, time <c>HH:mm</c>, the rest as text. The intake checks them exactly as the arguments of
/// <c>weibel brief</c>; topic and business number share one field and go to the intake as one of the two.
/// </summary>
public sealed partial class NewRunForm
{
    public const string DefaultTime = "10:00";

    public string? Date { get; set; }

    public string? Time { get; set; } = DefaultTime;

    public string? From { get; set; }

    /// <summary>«Thema oder Geschäftsnummer»: a business number when it is nothing but one, otherwise a topic.</summary>
    public string? Subject { get; set; }

    public const string MalformedBusinessNumber = "Geschäftsnummern haben die Form 24.012.";

    public string? To { get; set; } = BriefingRequest.DefaultDestination;

    public string? Language { get; set; } = "de";

    public string? Buffer { get; set; } = BriefingRequest.DefaultBufferMinutes.ToString(CultureInfo.InvariantCulture);

    /// <summary>The model of this briefing (spec 004, AK-4.3); only with accounts, prefilled from the account.</summary>
    public string? Model { get; set; }

    /// <summary>A form with the suggested appointment: tomorrow in Zurich at 10:00.</summary>
    public static NewRunForm WithSuggestion(TimeProvider clock) => new()
    {
        Date = SwissTime.Now(clock).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
    };

    /// <summary>The model property that shows the messages of an intake field.</summary>
    public static string PropertyOf(IntakeField field) => field switch
    {
        IntakeField.Date => nameof(Date),
        IntakeField.Time => nameof(Time),
        IntakeField.From => nameof(From),
        IntakeField.To => nameof(To),
        IntakeField.Topic or IntakeField.BusinessNumber => nameof(Subject),
        IntakeField.Language => nameof(Language),
        IntakeField.Buffer => nameof(Buffer),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    /// <summary>
    /// Time fields on phones may send seconds (<c>10:00:00</c>, seen in Chromium with mobile emulation); the intake
    /// expects HH:MM like the CLI. Zero seconds are dropped, anything else stays for the intake to judge.
    /// </summary>
    public static string? WithoutZeroSeconds(string? time) =>
        time is { Length: > 5 } value && Regex.IsMatch(value, @"^\d{2}:\d{2}:00(\.0+)?$") ? value[..5] : time;

    /// <summary>
    /// What the shared field holds (AK-3.4): spaces at the ends do not count; a business number in the format of the
    /// intake (<see cref="Intake.IsBusinessNumber"/>), digits and dots in another format, or a topic.
    /// </summary>
    public static (SubjectKind Kind, string? Value) Detect(string? subject)
    {
        var value = subject?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return (SubjectKind.Empty, null);
        }

        if (Intake.IsBusinessNumber(value))
        {
            return (SubjectKind.BusinessNumber, value);
        }

        return (DigitsAndDots().IsMatch(value) ? SubjectKind.Malformed : SubjectKind.Topic, value);
    }

    /// <summary>
    /// The input of the intake and the errors the form finds before it: a buffer that is no whole number (the CLI
    /// parses its option itself, here the text field arrives as text) and digits that miss the format of a business
    /// number (AK-3.4). A field with such an error goes to the intake empty; nothing starts while there are errors.
    /// </summary>
    public (BriefingInput Input, IReadOnlyList<IntakeError> Errors) ToInput()
    {
        List<IntakeError> errors = [];
        int? buffer = null;
        if (!string.IsNullOrWhiteSpace(Buffer))
        {
            if (int.TryParse(Buffer.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var minutes))
            {
                buffer = minutes;
            }
            else
            {
                errors.Add(new IntakeError(IntakeField.Buffer, $"Puffer muss eine ganze Zahl von 0 bis {BriefingRequest.MaxBufferMinutes} Minuten sein."));
            }
        }

        var (kind, value) = Detect(Subject);
        if (kind == SubjectKind.Malformed)
        {
            errors.Add(new IntakeError(IntakeField.BusinessNumber, MalformedBusinessNumber));
        }

        return (new BriefingInput
        {
            Date = Date,
            Time = WithoutZeroSeconds(Time),
            From = From,
            To = To,
            Topic = kind == SubjectKind.Topic ? value : null,
            BusinessNumber = kind == SubjectKind.BusinessNumber ? value : null,
            Language = Language,
            BufferMinutes = buffer,
        }, errors);
    }

    [GeneratedRegex(@"^[\d.]+\z")]
    private static partial Regex DigitsAndDots();
}
