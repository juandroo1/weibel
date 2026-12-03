using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

using Weibel.Core.Budget;
using Weibel.Core.Configuration;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Core.Travel;

namespace Weibel.Agents.Travel;

/// <summary>
/// Travel agent (AK-3.1 to AK-3.3): plans the trip with the Perron tools only, records every Perron result in the
/// run's <see cref="TravelLog"/> and checks the plan against it.
/// </summary>
public sealed partial class TravelAgent
{
    public const string AgentName = "travel";

    /// <summary>
    /// A connection that arrives in time and leaves up to this many minutes later than the recommendation is accepted
    /// (fewer transfers); the same tolerance as <c>travel_check</c> (plan.md, section 8).
    /// </summary>
    public const int LatestToleranceMinutes = 10;

    /// <summary>The Perron tools, and nothing else (AK-3.1).</summary>
    public static readonly IReadOnlyList<string> AllowedTools = ["find_stops", "plan_trip", "get_departures"];

    private readonly AIAgent agent;
    private readonly ToolAllowlist allowlist = new(AgentName, AllowedTools);
    private readonly TravelLog log;

    /// <param name="perronTools">Tools of the Perron MCP server; others are filtered out.</param>
    /// <param name="backend">For tests: replaces the LLM backend, e.g. with a fake chat client.</param>
    public TravelAgent(WeibelConfiguration configuration, IEnumerable<AITool> perronTools, TravelLog log, RunBudget budget, IChatClient? backend = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(perronTools);
        this.log = log ?? throw new ArgumentNullException(nameof(log));

        var tools = allowlist.Filter(perronTools)
            .Select(tool => tool is AIFunction function ? new TravelLoggingTool(function, log) : tool)
            .ToList();
        agent = AgentFactory.Create(configuration, AgentName, configuration.Models.Travel, allowlist, tools, budget, backend);
    }

    /// <exception cref="BudgetExceededException">The run's budget is used up.</exception>
    public async Task<TravelPlan> RunAsync(BriefingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var response = await agent.RunAsync<TravelAnswer>(UserMessage(request), cancellationToken: cancellationToken);

        using var activity = WeibelTelemetry.Source.StartActivity("travel.validate");
        var plan = Validate(response.Result, request.ArriveBy, request.To, log, allowlist.Rejected);
        activity?.SetTag("weibel.travel.recommended", plan.Recommended is { } connection ? Local(connection.Departure) : null);
        activity?.SetTag("weibel.travel.issues", plan.Issues.Count);
        activity?.SetTag("weibel.travel.perron_results", log.Entries.Count);
        foreach (var issue in plan.Issues)
        {
            activity?.AddEvent(new ActivityEvent("travel_issue", tags: new ActivityTagsCollection { ["weibel.issue"] = issue.Message }));
        }

        return plan;
    }

    /// <summary>The task for the agent, built from the checked request without an LLM.</summary>
    public static string UserMessage(BriefingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return string.Join('\n',
            $"Startort: {request.From}",
            $"Zielhaltestelle: {request.To}",
            $"Termin: {SwissTime.Format(request.Appointment)} (Europe/Zurich), Puffer {request.BufferMinutes} Minuten",
            $"Späteste Ankunft: {Local(request.ArriveBy)}",
            request.Language == BriefingLanguage.Fr ? "Sprache der Hinweise: Französisch (fr)" : "Sprache der Hinweise: Deutsch (de)");
    }

    /// <summary>
    /// Converts the answer to Zurich times and checks it against the Perron results of this run (AK-3.2, AK-3.3):
    /// valid times, departure before arrival, arrival by <paramref name="arriveBy"/>, both connections seen in a
    /// Perron result, no connection of the same result that arrives in time and leaves more than
    /// <see cref="LatestToleranceMinutes"/> later, alternative leaving earlier. Problems go to Issues; nothing is corrected.
    /// </summary>
    /// <param name="destination">The requested destination: the Perron result of a connection must lead there (AK-8.1).</param>
    public static TravelPlan Validate(TravelAnswer? answer, DateTimeOffset arriveBy, string destination, TravelLog log, IReadOnlyList<RejectedToolCall> rejectedToolCalls)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(destination);
        var issues = new List<TravelIssue>();
        var notes = (answer?.Notes ?? []).Select(note => note?.Trim() ?? "").Where(note => note.Length > 0 && !Prompts.Leaks(note)).ToList();

        var recommended = Convert(answer?.Recommended, TravelRole.Recommended, issues);
        var alternative = Convert(answer?.Alternative, TravelRole.Alternative, issues);

        if (recommended is null)
        {
            if (answer?.Recommended is null && !notes.Contains(TravelPlan.NoConnectionNote))
            {
                notes.Add(TravelPlan.NoConnectionNote);
            }
        }
        else
        {
            if (recommended.Arrival > arriveBy)
            {
                issues.Add(new TravelIssue(TravelIssueKind.ArrivesTooLate, TravelRole.Recommended, $"Empfehlung kommt um {SwissTime.Format(recommended.Arrival)} an, nach der spätesten Ankunft {SwissTime.Format(arriveBy)}."));
            }

            var seen = Seen(recommended, log);
            if (seen is null)
            {
                issues.Add(new TravelIssue(TravelIssueKind.NotSeen, TravelRole.Recommended, $"Empfehlung {Describe(recommended)} steht in keinem Perron-Ergebnis dieses Laufs."));
            }
            else if (!LeadsTo(seen, destination))
            {
                issues.Add(new TravelIssue(TravelIssueKind.WrongDestination, TravelRole.Recommended, $"Empfehlung führt nach {StopName(seen.To)}, nicht nach {destination}."));
            }
            else
            {
                var later = seen.Connections
                    .Where(connection => connection.Arrival <= arriveBy && connection.Departure > recommended.Departure.AddMinutes(LatestToleranceMinutes))
                    .MaxBy(connection => connection.Departure);
                if (later is not null)
                {
                    var minutes = (int)(later.Departure - recommended.Departure).TotalMinutes;
                    issues.Add(new TravelIssue(TravelIssueKind.LaterMissed, TravelRole.Recommended, $"Spätere Verbindung übersehen: {SwissTime.Format(later.Departure)} → {later.Arrival.ToString("HH:mm", CultureInfo.InvariantCulture)} kommt rechtzeitig an und fährt {minutes} Minuten später ab."));
                }
            }
        }

        if (alternative is not null)
        {
            var seen = Seen(alternative, log);
            if (seen is null)
            {
                issues.Add(new TravelIssue(TravelIssueKind.NotSeen, TravelRole.Alternative, $"Alternative {Describe(alternative)} steht in keinem Perron-Ergebnis dieses Laufs."));
            }
            else if (!LeadsTo(seen, destination))
            {
                issues.Add(new TravelIssue(TravelIssueKind.WrongDestination, TravelRole.Alternative, $"Alternative führt nach {StopName(seen.To)}, nicht nach {destination}."));
            }

            if (recommended is not null && alternative.Departure >= recommended.Departure)
            {
                issues.Add(new TravelIssue(TravelIssueKind.AlternativeNotEarlier, TravelRole.Alternative, "Alternative fährt nicht vor der Empfehlung ab."));
            }

            if (alternative.Arrival > arriveBy)
            {
                issues.Add(new TravelIssue(TravelIssueKind.ArrivesTooLate, TravelRole.Alternative, $"Alternative kommt um {SwissTime.Format(alternative.Arrival)} an, nach der spätesten Ankunft {SwissTime.Format(arriveBy)}."));
            }
        }

        return new TravelPlan(recommended, alternative, notes, issues, arriveBy, rejectedToolCalls);
    }

    /// <summary>
    /// The stop of the result is the destination or a stop in it: «Bern» accepts «Bern, Bundesplatz» and «Bern Wankdorf»,
    /// not «Zürich HB». Case, accents and the stop id in brackets are ignored.
    /// </summary>
    public static bool LeadsTo(PerronTrips trips, string destination)
    {
        ArgumentNullException.ThrowIfNull(trips);
        var stop = Plain(StopName(trips.To));
        var wanted = Plain(destination);
        return wanted.Length > 0 && (stop == wanted || stop.StartsWith(wanted + ",", StringComparison.Ordinal) || stop.StartsWith(wanted + " ", StringComparison.Ordinal));
    }

    /// <summary>"Bern, Bundesplatz (8590048)" → "Bern, Bundesplatz".</summary>
    private static string StopName(string stop) => StopId().Replace(stop, "").Trim();

    private static string Plain(string text)
    {
        var decomposed = text.Trim().Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        {
            plain.Append(char.ToLowerInvariant(c));
        }

        return Whitespace().Replace(plain.ToString(), " ");
    }

    [GeneratedRegex(@"\s*\(\d+\)\s*$")]
    private static partial Regex StopId();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static PerronTrips? Seen(TravelConnection connection, TravelLog log) =>
        log.Connections.FirstOrDefault(entry => entry.Connection.Departure == connection.Departure && entry.Connection.Arrival == connection.Arrival).Trips;

    private static TravelConnection? Convert(ConnectionAnswer? answer, TravelRole role, List<TravelIssue> issues)
    {
        if (answer is null)
        {
            return null;
        }

        var label = role == TravelRole.Recommended ? "Empfehlung" : "Alternative";
        string?[] texts = [answer.From, answer.To, .. (answer.Legs ?? []).SelectMany(leg => new[] { leg.Kind, leg.Line, leg.From, leg.To, leg.DeparturePlatform, leg.ArrivalPlatform, leg.Departure, leg.Arrival }), answer.Departure, answer.Arrival];
        if (texts.Any(Prompts.Leaks))
        {
            // AK-8.1: the connection is not kept, and its text appears nowhere.
            issues.Add(new TravelIssue(TravelIssueKind.Canary, role, $"{label} enthält vertrauliche Angaben aus den Instruktionen."));
            Activity.Current?.AddEvent(new ActivityEvent("canary_detected"));
            return null;
        }
        var departure = Time(answer.Departure, role, $"{label}: Abfahrt", issues);
        var arrival = Time(answer.Arrival, role, $"{label}: Ankunft", issues);
        if (departure is null || arrival is null)
        {
            return null;
        }

        if (departure >= arrival)
        {
            issues.Add(new TravelIssue(TravelIssueKind.InvalidConnection, role, $"{label}: Abfahrt {SwissTime.Format(departure.Value)} liegt nicht vor der Ankunft {SwissTime.Format(arrival.Value)}."));
        }

        var legs = (answer.Legs ?? []).Select(leg => new TravelLeg(
            leg.Kind?.Trim() ?? "",
            leg.Line?.Trim(),
            leg.From?.Trim() ?? "",
            leg.Departure is null ? null : Time(leg.Departure, role, $"{label}: Teilstrecke ab {leg.From}", issues),
            leg.DeparturePlatform?.Trim(),
            leg.To?.Trim() ?? "",
            leg.Arrival is null ? null : Time(leg.Arrival, role, $"{label}: Teilstrecke bis {leg.To}", issues),
            leg.ArrivalPlatform?.Trim(),
            leg.WalkMinutes)).ToList();

        return new TravelConnection(departure.Value, arrival.Value, answer.From?.Trim() ?? "", answer.To?.Trim() ?? "", answer.Transfers, legs);
    }

    private static DateTimeOffset? Time(string? text, TravelRole role, string what, List<TravelIssue> issues)
    {
        var value = text?.Trim() ?? "";
        if (DateTime.TryParseExact(value, ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            && SwissTime.TryCreate(DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local), out var time))
        {
            return time;
        }

        issues.Add(new TravelIssue(TravelIssueKind.InvalidConnection, role, $"{what}: Zeit '{value}' ist ungültig (erwartet JJJJ-MM-TTTHH:MM)."));
        return null;
    }

    private static string Describe(TravelConnection connection) =>
        $"{SwissTime.Format(connection.Departure)} → {connection.Arrival.ToString("HH:mm", CultureInfo.InvariantCulture)}";

    /// <summary>Local time in Zurich without offset, the format of Perron's <c>datetime</c>: 2026-12-08T09:45.</summary>
    private static string Local(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, SwissTime.Zone).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
}
