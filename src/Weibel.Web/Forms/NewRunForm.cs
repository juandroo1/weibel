using System.Globalization;

using Weibel.Core.Requests;
using Weibel.Workflow.Intake;

namespace Weibel.Web.Forms;

/// <summary>
/// Inputs of the form «Neuer Lauf» (spec 002, AK-1.1) as the browser sends them: date <c>yyyy-MM-dd</c>, time
/// <c>HH:mm</c>, the rest as text. The intake checks them exactly as the arguments of <c>weibel brief</c>.
/// </summary>
public sealed class NewRunForm
{
    public const string DefaultTime = "10:00";

    public string? Date { get; set; }

    public string? Time { get; set; } = DefaultTime;

    public string? From { get; set; }

    public string? Topic { get; set; }

    public string? BusinessNumber { get; set; }

    public string? To { get; set; } = BriefingRequest.DefaultDestination;

    public string? Language { get; set; } = "de";

    public string? Buffer { get; set; } = BriefingRequest.DefaultBufferMinutes.ToString(CultureInfo.InvariantCulture);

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
        IntakeField.Topic => nameof(Topic),
        IntakeField.BusinessNumber => nameof(BusinessNumber),
        IntakeField.Language => nameof(Language),
        IntakeField.Buffer => nameof(Buffer),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    /// <summary>
    /// Time fields on phones may send seconds (<c>10:00:00</c>, seen in Chromium with mobile emulation); the intake
    /// expects HH:MM like the CLI. Zero seconds are dropped, anything else stays for the intake to judge.
    /// </summary>
    public static string? WithoutZeroSeconds(string? time) =>
        time is { Length: > 5 } value && System.Text.RegularExpressions.Regex.IsMatch(value, @"^\d{2}:\d{2}:00(\.0+)?$") ? value[..5] : time;

    /// <summary>
    /// The input of the intake, or the message for a buffer that is no whole number: the CLI parses its option
    /// itself, here the text field arrives as text (an input of type number sends "" for anything else).
    /// </summary>
    public (BriefingInput? Input, string? BufferError) ToInput()
    {
        int? buffer = null;
        if (!string.IsNullOrWhiteSpace(Buffer))
        {
            if (!int.TryParse(Buffer.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var minutes))
            {
                return (null, $"Puffer muss eine ganze Zahl von 0 bis {BriefingRequest.MaxBufferMinutes} Minuten sein.");
            }

            buffer = minutes;
        }

        return (new BriefingInput
        {
            Date = Date,
            Time = WithoutZeroSeconds(Time),
            From = From,
            To = To,
            Topic = Topic,
            BusinessNumber = BusinessNumber,
            Language = Language,
            BufferMinutes = buffer,
        }, null);
    }
}
