using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Travel;
using Weibel.Core.Requests;
using Weibel.Core.Sources;
using Weibel.Workflow.Checks;
using Weibel.Workflow.Runs;

namespace Weibel.Workflow.Output;

/// <summary>
/// Renders the briefing as Markdown without an LLM (AK-4.1, AK-4.2, AK-4.5), in the language of the request: header,
/// the author's four sections with [n] after each sentence, «Anreise» from the travel plan, the research's gaps, the
/// «Datenstand» and the source list from the registry (never from the model).
/// </summary>
public static partial class BriefingMarkdown
{
    /// <param name="note">The «Prüfvermerk» of the fact check; without it the section is left out.</param>
    /// <param name="outages">MCP servers that were not reachable (AK-8.3): a warning below the appointment; without
    /// Parlament-RAG the content sections, research notes, «Datenstand» and sources are left out.</param>
    public static string Render(
        Briefing briefing, BriefingRequest request, SourceRegistry sources, TravelPlan? travel, FactCheckNote? note = null, IReadOnlyList<SourceOutage>? outages = null)
    {
        ArgumentNullException.ThrowIfNull(briefing);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(sources);

        var t = Texts.For(request.Language);
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"# {t.Title}: {request.Subject}");
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"{t.Appointment}: {SwissTime.Format(request.Appointment)}, {t.Place}");

        var withoutResearch = outages?.Any(outage => outage.Server == DataSource.Parlament) == true;
        var withoutTravel = outages?.Any(outage => outage.Server == DataSource.Perron) == true;
        if (withoutResearch)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"> **{t.Warning}:** {t.WithoutResearch}");
        }

        if (withoutTravel)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"> **{t.Warning}:** {t.WithoutTravel}");
        }

        foreach (var section in withoutResearch ? [] : Enum.GetValues<BriefingSection>())
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {t.Heading(section)}").AppendLine();
            var paragraphs = briefing.Paragraphs(section);
            if (paragraphs.Count == 0)
            {
                text.AppendLine(t.EmptySection);
                continue;
            }

            text.AppendLine(string.Join("\n\n", paragraphs.Select(paragraph => string.Join(' ', paragraph.Sentences.Select(Cite)))));
        }

        text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {t.Travel}").AppendLine();
        if (withoutTravel)
        {
            text.AppendLine(t.TravelUnavailable);
        }
        else
        {
            Travel(text, travel, request, t);
        }

        if (!withoutResearch && briefing.Gaps.Count > 0)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {t.Gaps}").AppendLine();
            foreach (var gap in briefing.Gaps)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"- {(gap == ResearchFindings.NoFindingsGap ? t.NoFindings : gap)}");
            }
        }

        if (!withoutResearch)
        {
            text.AppendLine().AppendLine(Coverage(briefing.Coverage, t));
        }

        if (note is not null)
        {
            var heading = request.Language == BriefingLanguage.Fr ? NoteTexts.French.Heading : NoteTexts.German.Heading;
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {heading}").AppendLine().AppendLine(Note(note, request.Language));
        }

        if (!withoutResearch && briefing.Citations.Count > 0)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {t.Sources}").AppendLine();
            foreach (var citation in briefing.Citations)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"- [{citation.N}] {Source(citation.SourceId, sources, t)}");
            }
        }

        return text.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    /// <summary>The sentence with its numbers before the closing punctuation: «… ausbauen [1][3].»</summary>
    public static string Cite(BriefingSentence sentence)
    {
        ArgumentNullException.ThrowIfNull(sentence);
        if (sentence.Citations.Count == 0)
        {
            return sentence.Text;
        }

        var marks = string.Concat(sentence.Citations.Select(n => $"[{n}]"));
        var body = sentence.Text;
        return body.Length > 0 && body[^1] is '.' or '!' or '?'
            ? $"{body[..^1]} {marks}{body[^1]}"
            : $"{body} {marks}";
    }

    /// <summary>«Datenstand» of the corpus (AK-4.5).</summary>
    public static string Coverage(Coverage? coverage, BriefingLanguage language) => Coverage(coverage, Texts.For(language));

    private static string Coverage(Coverage? coverage, Texts t)
    {
        if (coverage is not { First: { } first, Last: { } last })
        {
            return $"{t.CoverageLabel}: {t.Unknown}.";
        }

        var line = $"{t.CoverageLabel}: {string.Format(CultureInfo.InvariantCulture, t.Range, Date(first), Date(last))}.";
        return coverage.Partial ? $"{line} {t.Partial}" : line;
    }

    private static void Travel(StringBuilder text, TravelPlan? travel, BriefingRequest request, Texts t)
    {
        if (travel is null)
        {
            text.AppendLine(t.NoTravel);
            return;
        }

        if (travel.Recommended is { } recommended)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"**{t.Recommended}:** {Summary(recommended, t)}").AppendLine();
            Legs(text, recommended, t);
            var atDoor = recommended.Arrival.AddMinutes(request.WalkMinutes);
            text.AppendLine().AppendLine(string.Format(CultureInfo.InvariantCulture, t.Walk, request.WalkMinutes, Time(atDoor, recommended.Departure), Time(request.Appointment, recommended.Departure)));
        }
        else
        {
            text.AppendLine(t.NoConnection);
        }

        if (travel.Alternative is { } alternative)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"**{t.Alternative}:** {Summary(alternative, t)}").AppendLine();
            Legs(text, alternative, t);
        }

        var notes = travel.Notes.Where(note => note != TravelPlan.NoConnectionNote).ToList();
        if (notes.Count > 0)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"{t.Notes}:");
            foreach (var note in notes)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"- {note}");
            }
        }
    }

    private static string Summary(TravelConnection connection, Texts t) =>
        string.Format(CultureInfo.InvariantCulture, t.Connection, SwissTime.Format(connection.Departure), connection.From, Time(connection.Arrival, connection.Departure), connection.To, t.Transfers(connection.Transfers));

    private static void Legs(StringBuilder text, TravelConnection connection, Texts t)
    {
        foreach (var leg in connection.Legs)
        {
            if (leg.Kind == "walk")
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"- {(leg.WalkMinutes is { } minutes ? string.Format(CultureInfo.InvariantCulture, t.WalkLeg, minutes) : t.WalkLegWithout)} {leg.To}");
                continue;
            }

            text.AppendLine(CultureInfo.InvariantCulture,
                $"- {leg.Line ?? "?"}: {leg.From} {Time(leg.Departure, connection.Departure)}{Platform(leg.DeparturePlatform, t)} → {leg.To} {Time(leg.Arrival, connection.Departure)}{Platform(leg.ArrivalPlatform, t)}");
        }
    }

    private static string Platform(string? platform, Texts t) => string.IsNullOrWhiteSpace(platform) ? "" : $" ({t.Platform} {platform})";

    /// <summary>"09:29", or the full date when the time is on another day than <paramref name="day"/>.</summary>
    private static string Time(DateTimeOffset? value, DateTimeOffset day)
    {
        if (value is not { } time)
        {
            return "?";
        }

        var local = TimeZoneInfo.ConvertTime(time, SwissTime.Zone);
        return local.Date == TimeZoneInfo.ConvertTime(day, SwissTime.Zone).Date
            ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
            : SwissTime.Format(time);
    }

    private static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>Speech: speaker (group), council, date, URL; business: number, title, URL (AK-4.2).</summary>
    private static string Source(SourceId id, SourceRegistry sources, Texts t)
    {
        if (!sources.TryGet(id, out var source))
        {
            return id.Value;
        }

        var url = source.Url ?? t.NoUrl;
        var title = source.Title is null ? null : Whitespace().Replace(source.Title, " ").Trim();
        if (source.SourceType == "business")
        {
            var number = source.BusinessNumbers.FirstOrDefault();
            return string.Join(", ", new[] { string.Join(' ', new[] { number, title }.Where(part => !string.IsNullOrEmpty(part))), url }.Where(part => part.Length > 0));
        }

        var speaker = source.SpeakerName is null ? title ?? id.Value : source.ParlGroup is null ? source.SpeakerName : $"{source.SpeakerName} ({source.ParlGroup})";
        var parts = new List<string> { speaker };
        if (source.Council is not null)
        {
            parts.Add(t.Council(source.Council));
        }

        if (source.Date is { } date)
        {
            parts.Add(Date(date));
        }

        parts.Add(url);
        return string.Join(", ", parts);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private sealed record Texts(
        string Title,
        string Appointment,
        string Place,
        string[] Headings,
        string Travel,
        string Gaps,
        string Sources,
        string EmptySection,
        string NoFindings,
        string CoverageLabel,
        string Range,
        string Partial,
        string Unknown,
        string NoTravel,
        string NoConnection,
        string Recommended,
        string Alternative,
        string Connection,
        string Walk,
        string WalkLeg,
        string WalkLegWithout,
        string Platform,
        string Notes,
        string NoUrl,
        string[] TransferWords,
        Dictionary<string, string> Councils,
        string Warning,
        string WithoutResearch,
        string WithoutTravel,
        string TravelUnavailable)
    {
        public static readonly Texts German = new(
            "Briefing",
            "Termin",
            "Bundeshaus, Bern",
            ["Worum geht es", "Stand des Geschäfts", "Positionen im Rat", "Offene Punkte"],
            "Anreise",
            "Hinweise zur Recherche",
            "Quellen",
            "Keine belegten Angaben in den Quellen dieses Laufs.",
            "Keine belegbaren Erkenntnisse gefunden.",
            "Datenstand Parlament-RAG",
            "{0} bis {1}",
            "Die Anfrage reicht über diesen Zeitraum hinaus.",
            "unbekannt",
            "Keine Anreise verfügbar.",
            "Keine Verbindung gefunden.",
            "Empfehlung",
            "Alternative",
            "ab {0} {1}, an {2} {3} ({4})",
            "Danach Fussweg zum Bundeshaus, rund {0} Minuten: Ankunft ca. {1}. Termin {2}.",
            "Fussweg {0} Min. bis",
            "Fussweg bis",
            "Gleis/Kante",
            "Hinweise",
            "ohne URL",
            ["ohne Umstieg", "1 Umstieg", "{0} Umstiege"],
            new(StringComparer.OrdinalIgnoreCase) { ["NR"] = "Nationalrat", ["SR"] = "Ständerat", ["VB"] = "Vereinigte Bundesversammlung" },
            "Achtung",
            "Parlament-RAG war nicht erreichbar. Dieses Briefing enthält nur die Anreise, ohne Recherche und ohne Faktencheck.",
            "Perron war nicht erreichbar. Dieses Briefing enthält keine Anreise; der Kalender enthält nur den Termin.",
            "Keine Anreise: Perron war nicht erreichbar.");

        public static readonly Texts French = new(
            "Briefing",
            "Rendez-vous",
            "Palais fédéral, Berne",
            ["De quoi s'agit-il", "État de l'objet", "Positions au conseil", "Points ouverts"],
            "Trajet",
            "Remarques sur la recherche",
            "Sources",
            "Aucune information étayée dans les sources de cette recherche.",
            "Aucun résultat étayé trouvé.",
            "État des données Parlament-RAG",
            "du {0} au {1}",
            "La demande dépasse cette période.",
            "inconnu",
            "Aucun trajet disponible.",
            "Aucune correspondance trouvée.",
            "Recommandation",
            "Alternative",
            "départ {0} {1}, arrivée {2} {3} ({4})",
            "Ensuite à pied jusqu'au Palais fédéral, environ {0} minutes : arrivée vers {1}. Rendez-vous {2}.",
            "À pied {0} min jusqu'à",
            "À pied jusqu'à",
            "voie/quai",
            "Remarques",
            "sans URL",
            ["direct", "1 correspondance", "{0} correspondances"],
            new(StringComparer.OrdinalIgnoreCase) { ["NR"] = "Conseil national", ["SR"] = "Conseil des États", ["VB"] = "Assemblée fédérale (Chambres réunies)" },
            "Attention",
            "Parlament-RAG n'était pas accessible. Ce briefing ne contient que le trajet, sans recherche ni vérification des faits.",
            "Perron n'était pas accessible. Ce briefing ne contient pas de trajet; le calendrier ne contient que le rendez-vous.",
            "Pas de trajet: Perron n'était pas accessible.");

        public static Texts For(BriefingLanguage language) => language == BriefingLanguage.Fr ? French : German;

        public string Heading(BriefingSection section) => Headings[(int)section];

        public string Transfers(int count) => count switch
        {
            0 => TransferWords[0],
            1 => TransferWords[1],
            _ => string.Format(CultureInfo.InvariantCulture, TransferWords[2], count),
        };

        public string Council(string code) => Councils.TryGetValue(code, out var name) ? name : code;
    }
}
