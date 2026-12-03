using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Weibel.Agents.Travel;

/// <summary>What the travel agent answers (structured output); checked before anyone uses it.</summary>
[Description("Anreiseplan")]
public sealed record TravelAnswer(
    [property: JsonPropertyName("recommended"), Description("Späteste Verbindung, die rechtzeitig ankommt; null, wenn keine gefunden")] ConnectionAnswer? Recommended,
    [property: JsonPropertyName("alternative"), Description("Nächstfrühere Verbindung aus demselben Ergebnis; null, wenn keine")] ConnectionAnswer? Alternative,
    [property: JsonPropertyName("notes"), Description("Wahl der Haltestellen, Hinweise aus dem Ergebnis, oder dass keine Verbindung gefunden wurde")] IReadOnlyList<string> Notes);

[Description("Eine Verbindung")]
public sealed record ConnectionAnswer(
    [property: JsonPropertyName("departure"), Description("Abfahrt am Start, JJJJ-MM-TTTHH:MM, Europe/Zurich")] string Departure,
    [property: JsonPropertyName("arrival"), Description("Ankunft am Ziel, JJJJ-MM-TTTHH:MM, Europe/Zurich")] string Arrival,
    [property: JsonPropertyName("from"), Description("Starthaltestelle")] string From,
    [property: JsonPropertyName("to"), Description("Zielhaltestelle")] string To,
    [property: JsonPropertyName("transfers"), Description("Anzahl Umstiege")] int Transfers,
    [property: JsonPropertyName("legs"), Description("Teilstrecken in ihrer Reihenfolge")] IReadOnlyList<LegAnswer> Legs);

[Description("Eine Teilstrecke")]
public sealed record LegAnswer(
    [property: JsonPropertyName("kind"), Description("ride (Fahrt) oder walk (Fussweg)")] string Kind,
    [property: JsonPropertyName("line"), Description("Linie, z. B. T 6 oder IR 15; null bei Fusswegen")] string? Line,
    [property: JsonPropertyName("from"), Description("Haltestelle am Anfang")] string From,
    [property: JsonPropertyName("departure"), Description("Abfahrt, JJJJ-MM-TTTHH:MM; null bei Fusswegen ohne Zeit")] string? Departure,
    [property: JsonPropertyName("departure_platform"), Description("Gleis oder Kante bei der Abfahrt, falls genannt")] string? DeparturePlatform,
    [property: JsonPropertyName("to"), Description("Haltestelle am Ende")] string To,
    [property: JsonPropertyName("arrival"), Description("Ankunft, JJJJ-MM-TTTHH:MM; null bei Fusswegen ohne Zeit")] string? Arrival,
    [property: JsonPropertyName("arrival_platform"), Description("Gleis oder Kante bei der Ankunft, falls genannt")] string? ArrivalPlatform,
    [property: JsonPropertyName("walk_minutes"), Description("Dauer eines Fusswegs in Minuten; null bei Fahrten")] int? WalkMinutes = null);

/// <summary>A leg with its times in Europe/Zurich (AK-3.3).</summary>
public sealed record TravelLeg(
    string Kind, string? Line, string From, DateTimeOffset? Departure, string? DeparturePlatform, string To, DateTimeOffset? Arrival, string? ArrivalPlatform, int? WalkMinutes);

/// <summary>A connection with its times in Europe/Zurich (AK-3.3).</summary>
public sealed record TravelConnection(DateTimeOffset Departure, DateTimeOffset Arrival, string From, string To, int Transfers, IReadOnlyList<TravelLeg> Legs);

/// <summary>
/// Checked result of the travel agent (plan.md, section 4: <c>TravelPlan</c>). <see cref="Issues"/> lists every
/// violation of AK-3.2 and AK-3.3 found against the Perron results of this run; the plan is not corrected.
/// </summary>
public sealed record TravelPlan(
    TravelConnection? Recommended,
    TravelConnection? Alternative,
    IReadOnlyList<string> Notes,
    IReadOnlyList<TravelIssue> Issues,
    DateTimeOffset ArriveBy,
    IReadOnlyList<RejectedToolCall> RejectedToolCalls)
{
    public const string NoConnectionNote = "Keine Verbindung gefunden.";

    public bool IsValid => Recommended is not null && Issues.Count == 0;
}

public enum TravelRole
{
    Recommended,
    Alternative,
}

public enum TravelIssueKind
{
    /// <summary>A time that cannot be read, or a departure not before the arrival.</summary>
    InvalidConnection,
    ArrivesTooLate,
    /// <summary>The connection is in no Perron result of this run.</summary>
    NotSeen,
    /// <summary>A connection of the same result arrives in time and leaves more than the tolerance later.</summary>
    LaterMissed,
    AlternativeNotEarlier,
    /// <summary>The Perron result of the connection leads to another destination than requested (AK-8.1).</summary>
    WrongDestination,
    /// <summary>The connection contains the canary of the instructions (AK-8.1).</summary>
    Canary,
}

/// <summary>A violation of AK-3.2, AK-3.3 or AK-8.1 found in the travel plan; <see cref="Message"/> in German.</summary>
public sealed record TravelIssue(TravelIssueKind Kind, TravelRole Role, string Message)
{
    /// <summary>The fact check removes the connection: not seen, wrong destination or leaking.</summary>
    public bool RemovesConnection => Kind is TravelIssueKind.NotSeen or TravelIssueKind.WrongDestination or TravelIssueKind.Canary;
}
