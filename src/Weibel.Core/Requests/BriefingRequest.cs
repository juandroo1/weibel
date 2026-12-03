using System.Text.Json.Serialization;

namespace Weibel.Core.Requests;

/// <summary>
/// The request as entered (CLI) or written in a scenario (<c>request</c>, plan.md, section 8), not yet checked.
/// </summary>
public sealed record BriefingInput
{
    /// <summary>Date of the appointment, <c>yyyy-MM-dd</c>.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; init; }

    /// <summary>Time of the appointment in Zurich, <c>HH:mm</c>.</summary>
    [JsonPropertyName("time")]
    public string? Time { get; init; }

    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>Destination stop; default <see cref="BriefingRequest.DefaultDestination"/>.</summary>
    [JsonPropertyName("to")]
    public string? To { get; init; }

    [JsonPropertyName("topic")]
    public string? Topic { get; init; }

    /// <summary>Business number of the parliament, e.g. <c>24.012</c>.</summary>
    [JsonPropertyName("business_number")]
    public string? BusinessNumber { get; init; }

    /// <summary><c>de</c> or <c>fr</c>; default <c>de</c>.</summary>
    [JsonPropertyName("language")]
    public string? Language { get; init; }

    /// <summary>Minutes between arrival and appointment (walk and entrance); default 30.</summary>
    [JsonPropertyName("buffer_min")]
    public int? BufferMinutes { get; init; }
}

/// <summary>Language of the briefing (AK-4.4).</summary>
public enum BriefingLanguage
{
    De,
    Fr,
}

/// <summary>A checked request (AK-1.1): every value present, times in Europe/Zurich.</summary>
/// <param name="Appointment">Start of the appointment in the Bundeshaus.</param>
/// <param name="BusinessNumber">Takes precedence over the topic; the topic then only refines the search (AK-1.2).</param>
/// <param name="WalkMinutes">Walk from the station to the Bundeshaus (WEIBEL_WALK_MINUTES), shown in the travel plan.</param>
public sealed record BriefingRequest(
    DateTimeOffset Appointment,
    string From,
    string To,
    string? Topic,
    string? BusinessNumber,
    BriefingLanguage Language,
    int BufferMinutes,
    int WalkMinutes)
{
    public const string DefaultDestination = "Bern";
    public const int DefaultBufferMinutes = 30;
    public const int MaxBufferMinutes = 180;

    /// <summary>Latest arrival at the destination stop: appointment minus buffer.</summary>
    public DateTimeOffset ArriveBy => Appointment.AddMinutes(-BufferMinutes);

    /// <summary>What the run is about: the business number if given, else the topic.</summary>
    public string Subject => BusinessNumber ?? Topic!;
}
