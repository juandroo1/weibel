using System.Text.Json.Nodes;

using ModelContextProtocol.Protocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Mocks.Replay;

/// <summary>
/// Parlament-RAG from recordings: <c>search_debates</c> searches lexically in all recorded hits of the set (the fixture
/// corpus) and answers in the format of the real server; <c>get_document</c> and <c>get_business</c> read by key.
/// </summary>
public sealed class ParlamentReplay : IReplay
{
    /// <summary>Share of the query words a hit must contain.</summary>
    public const double MinimumScore = 0.5;

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "der", "die", "das", "den", "dem", "des", "ein", "eine", "einer", "eines", "einem", "einen", "und", "oder", "zum", "zur",
        "von", "vom", "mit", "fur", "auf", "aus", "bei", "ist", "sind", "wird", "werden", "wurde", "nicht", "auch", "als", "wie",
        "was", "wer", "uber", "im", "in", "le", "la", "les", "des", "du", "de", "et", "ou", "un", "une", "pour", "sur", "dans", "au", "aux",
    };

    private readonly List<(JsonObject Hit, string Haystack, bool Own)> corpus;
    private readonly JsonNode? coverage;
    private readonly IReadOnlyList<RecordedCall> calls;

    /// <param name="ownCalls">The first calls belong to the set itself: their hits rank before the base set's at equal score.</param>
    public ParlamentReplay(IReadOnlyList<RecordedCall> calls, int ownCalls = 0)
    {
        this.calls = calls;
        var searches = calls
            .Select((call, index) => (Result: call.Tool == "search_debates" ? Replays.StructuredOf(call.Result) : null, Own: index < ownCalls))
            .Where(search => search.Result is not null)
            .ToList();
        coverage = searches.Select(search => search.Result!["coverage"]).FirstOrDefault(node => node is not null)?.DeepClone();
        corpus = [.. searches
            .SelectMany(search => (search.Result!["hits"]?.AsArray() ?? []).OfType<JsonObject>().Select(hit => (Hit: hit, search.Own)))
            .DistinctBy(entry => $"{entry.Hit["source_key"]}|{entry.Hit["language"]}|{entry.Hit["section"]}|{entry.Hit["text"]}")
            .Select(entry => (entry.Hit, Normalize.Text(string.Join(' ', entry.Hit["title"], entry.Hit["text"], entry.Hit["speaker_name"], entry.Hit["parl_group"], entry.Hit["business_numbers"]?.ToJsonString())), entry.Own))];
    }

    public CallToolResult Call(string tool, JsonObject arguments, bool empty) => tool switch
    {
        "search_debates" => Search(arguments, empty),
        "get_document" => Document(arguments, empty),
        "get_business" => Business(arguments, empty),
        _ => Replays.Text($"Unknown tool: {tool}", isError: true),
    };

    /// <summary>Query words for matching: normalized, without stop words, with a light stemming for German endings.</summary>
    public static IReadOnlyList<string> Words(string? query)
    {
        var words = Normalize.Text(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var content = words.Where(word => word.Length >= 3 && !StopWords.Contains(word)).Select(Stem).Distinct(StringComparer.Ordinal).ToList();
        return content.Count > 0 ? content : [.. words.Distinct(StringComparer.Ordinal)];
    }

    private static string Stem(string word)
    {
        foreach (var ending in (string[])["ungen", "en", "er", "es", "e", "n", "s"])
        {
            if (word.Length - ending.Length >= 5 && word.EndsWith(ending, StringComparison.Ordinal))
            {
                return word[..^ending.Length];
            }
        }

        return word;
    }

    private CallToolResult Search(JsonObject arguments, bool empty)
    {
        var query = Normalize.String(arguments, "query");
        var dateFrom = Normalize.String(arguments, "date_from");
        var dateTo = Normalize.String(arguments, "date_to");
        var result = new JsonObject
        {
            ["hits"] = new JsonArray(),
            ["coverage"] = Coverage(dateFrom, dateTo),
            ["out_of_range"] = OutOfRange(dateFrom, dateTo),
        };
        if (empty)
        {
            return Replays.Structured(result);
        }

        var words = Words(query);
        var council = Normalize.String(arguments, "council");
        var group = Normalize.Text(Normalize.String(arguments, "parl_group"));
        var speaker = Words(Normalize.String(arguments, "speaker"));
        var limit = Normalize.Int(arguments, "limit") ?? 10;

        var hits = corpus
            .Select(entry => (entry.Hit, entry.Own, Score: words.Count == 0 ? 0 : (double)words.Count(word => entry.Haystack.Contains(word, StringComparison.Ordinal)) / words.Count))
            .Where(entry => entry.Score >= MinimumScore)
            .Where(entry => council is null || entry.Hit["council"]?.ToString() == council)
            .Where(entry => dateFrom is null || string.CompareOrdinal(entry.Hit["date"]?.ToString(), dateFrom) >= 0)
            .Where(entry => dateTo is null || string.CompareOrdinal(entry.Hit["date"]?.ToString(), dateTo) <= 0)
            .Where(entry => group.Length == 0 || Normalize.Text(entry.Hit["parl_group"]?.ToString()) == group)
            .Where(entry => Normalize.String(arguments, "speaker") is null
                || speaker.All(word => Normalize.Text(entry.Hit["speaker_name"]?.ToString()).Contains(word, StringComparison.Ordinal)))
            .OrderByDescending(entry => entry.Score)
            .ThenByDescending(entry => entry.Own)
            .ThenByDescending(entry => entry.Hit["date"]?.ToString(), StringComparer.Ordinal)
            .Take(limit)
            .Select((entry, index) =>
            {
                var hit = entry.Hit.DeepClone().AsObject();
                hit["rank"] = index + 1;
                hit["similarity"] = Math.Round(entry.Score, 3);
                return (JsonNode)hit;
            })
            .ToList();

        result["hits"] = new JsonArray([.. hits]);
        var structured = Replays.Structured(result);
        return hits.Count > 0
            ? structured
            : Replays.Miss(structured, $"search_debates: kein Treffer im Fixture-Korpus ({corpus.Count} Abschnitte) für '{query}'");
    }

    private CallToolResult Document(JsonObject arguments, bool empty)
    {
        var key = Normalize.String(arguments, "source_key");
        var language = Normalize.String(arguments, "language");
        var recorded = empty ? null : calls
            .Where(call => call.Tool == "get_document" && call.Result.IsError != true && Normalize.String(call.Arguments, "source_key") == key)
            .Where(call => language is null || Replays.StructuredOf(call.Result)?["language"]?.ToString() == language)
            .OrderBy(call => Replays.StructuredOf(call.Result)?["language"]?.ToString() == "de" ? 0 : 1)
            .FirstOrDefault();
        if (recorded is not null)
        {
            return Replays.Copy(recorded.Result);
        }

        var notFound = Replays.Text($"Unknown source_key: {key}", isError: true);
        return empty ? notFound : Replays.Miss(notFound, $"get_document: keine Aufzeichnung für {key} ({language ?? "ohne Sprache"})");
    }

    private CallToolResult Business(JsonObject arguments, bool empty)
    {
        var number = Normalize.String(arguments, "business_number");
        var language = Normalize.String(arguments, "language") ?? "de";
        var limit = Normalize.Int(arguments, "speeches_limit") ?? 100;
        var recorded = empty ? null : calls.FirstOrDefault(call =>
            call.Tool == "get_business" && call.Result.IsError != true && call.Result.StructuredContent is not null
            && Normalize.String(call.Arguments, "business_number") == number
            && (Normalize.String(call.Arguments, "language") ?? "de") == language);
        if (recorded is not null)
        {
            var content = Replays.StructuredOf(recorded.Result)!;
            if (content["speeches"] is JsonArray speeches)
            {
                content["speeches"] = new JsonArray([.. speeches.Take(limit).Select(speech => speech?.DeepClone())]);
            }

            return Replays.Structured(content);
        }

        var none = Replays.Structured(new JsonObject
        {
            ["business"] = null,
            ["speeches"] = new JsonArray(),
            ["speeches_total"] = 0,
            ["coverage"] = coverage?.DeepClone(),
        });
        return empty ? none : Replays.Miss(none, $"get_business: keine Aufzeichnung für {number} ({language})");
    }

    private JsonNode? Coverage(string? dateFrom, string? dateTo)
    {
        if (coverage?.DeepClone() is not JsonObject result)
        {
            return null;
        }

        var first = result["first"]?.ToString();
        var last = result["last"]?.ToString();
        // Partial: a requested bound lies outside the corpus.
        result["partial"] = new[] { dateFrom, dateTo }.OfType<string>()
            .Any(bound => string.CompareOrdinal(bound, first) < 0 || string.CompareOrdinal(bound, last) > 0);
        return result;
    }

    private bool OutOfRange(string? dateFrom, string? dateTo)
    {
        var first = coverage?["first"]?.ToString();
        var last = coverage?["last"]?.ToString();
        return (dateFrom is not null && last is not null && string.CompareOrdinal(dateFrom, last) > 0)
            || (dateTo is not null && first is not null && string.CompareOrdinal(dateTo, first) < 0);
    }
}
