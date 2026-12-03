using System.Text.Json.Nodes;

using Weibel.Core.Mcp.Fixtures;
using Weibel.Mocks.Replay;

using static Weibel.Tests.Shared.Recordings;

namespace Weibel.Mocks.Tests;

/// <summary>Parlament-RAG replay (plan.md, section 3): lexical search in the fixture corpus, documents and businesses by key.</summary>
public class ParlamentReplayTests
{
    private static readonly RecordedCall[] Recorded =
    [
        Search(
            "Bahn",
            Hit("transcript:1", "NR", "2024-02-26", "Roth David", "S", "Der Ausbau der Bahninfrastruktur stärkt das Rückgrat der Wirtschaft."),
            Hit("transcript:2", "SR", "2024-03-13", "Schaffner Barbara", "GL", "Bei der Bahninfrastruktur darf die Digitalisierung nicht fehlen."),
            Hit("transcript:3", "NR", "2023-06-01", "Muster Anna", "V", "Die Landwirtschaft braucht faire Preise.")),
        Search("Bahn", Hit("transcript:1", "NR", "2024-02-26", "Roth David", "S", "Der Ausbau der Bahninfrastruktur stärkt das Rückgrat der Wirtschaft.")),
        Call("get_document", new JsonObject { ["source_key"] = "transcript:1" }, Structured(new JsonObject { ["source_key"] = "transcript:1", ["language"] = "de", ["text"] = "Volltext" })),
        Call(
            "get_business",
            new JsonObject { ["business_number"] = "23.055" },
            Structured(new JsonObject
            {
                ["business"] = new JsonObject { ["business_number"] = "23.055", ["title"] = "Bahninfrastrukturfonds" },
                ["speeches"] = new JsonArray(new JsonObject { ["source_key"] = "transcript:1" }, new JsonObject { ["source_key"] = "transcript:2" }),
                ["speeches_total"] = 2,
                ["coverage"] = null,
            })),
    ];

    private static readonly ParlamentReplay Replay = new(Recorded);

    private static JsonArray Hits(JsonObject arguments, out bool miss)
    {
        var result = Replay.Call("search_debates", arguments, empty: false);
        miss = result.Meta?.ContainsKey(McpFixtureFormat.FixtureMissMetaKey) == true;
        Assert.Equal(StructuredOf(result).ToJsonString(), TextOf(result));
        return StructuredOf(result)["hits"]!.AsArray();
    }

    private static List<string> Keys(JsonArray hits) => [.. hits.Select(hit => hit!["source_key"]!.GetValue<string>())];

    [Fact]
    public void Search_finds_words_in_compounds_and_ranks_like_the_server()
    {
        var hits = Hits(new JsonObject { ["query"] = "Ausbau der Bahninfrastruktur" }, out var miss);

        Assert.False(miss);
        Assert.Equal(["transcript:1", "transcript:2"], Keys(hits));
        Assert.Equal([1, 2], hits.Select(hit => hit!["rank"]!.GetValue<int>()));
        Assert.Equal(1.0, hits[0]!["similarity"]!.GetValue<double>());
        Assert.Equal(0.5, hits[1]!["similarity"]!.GetValue<double>());
    }

    [Fact]
    public void Own_recordings_rank_before_the_base_sets_at_equal_score()
    {
        // Set with base: own call first (older hit), then the base set's (newer hit), both fully matching.
        var replay = new ParlamentReplay(
            [
                Search("Bahn", Hit("transcript:9999001", "NR", "2024-03-05", "Muster Max", "V", "Der Ausbau der Bahninfrastruktur ist zentral.")),
                Search("Bahn", Hit("transcript:1", "NR", "2026-09-01", "Roth David", "S", "Der Ausbau der Bahninfrastruktur ist nötig.")),
            ],
            ownCalls: 1);

        var hits = StructuredOf(replay.Call("search_debates", new JsonObject { ["query"] = "Ausbau Bahninfrastruktur" }, empty: false))["hits"]!.AsArray();

        Assert.Equal(["transcript:9999001", "transcript:1"], Keys(hits));
    }

    [Fact]
    public void Corpus_has_each_hit_once()
    {
        Assert.Single(Hits(new JsonObject { ["query"] = "Rückgrat" }, out _));
    }

    [Theory]
    [InlineData("council", "SR", "transcript:2")]
    [InlineData("date_from", "2024-03-01", "transcript:2")]
    [InlineData("date_to", "2024-02-28", "transcript:1")]
    [InlineData("parl_group", "gl", "transcript:2")]
    [InlineData("speaker", "Roth David", "transcript:1")]
    [InlineData("limit", "1", "transcript:2")]
    public void Search_applies_filters_and_limit(string filter, string value, string expected)
    {
        var arguments = new JsonObject { ["query"] = "Bahninfrastruktur" };
        arguments[filter] = filter == "limit" ? int.Parse(value, System.Globalization.CultureInfo.InvariantCulture) : value;

        Assert.Equal([expected], Keys(Hits(arguments, out _)));
    }

    [Fact]
    public void Search_without_match_is_an_empty_result_marked_as_fixture_miss()
    {
        var hits = Hits(new JsonObject { ["query"] = "Kernenergie Ausstieg" }, out var miss);

        Assert.Empty(hits);
        Assert.True(miss);
    }

    [Fact]
    public void Search_reports_coverage_like_the_server()
    {
        var result = StructuredOf(Replay.Call("search_debates", new JsonObject { ["query"] = "Bahn", ["date_from"] = "2027-01-01" }, empty: false));

        Assert.True(result["out_of_range"]!.GetValue<bool>());
        Assert.True(result["coverage"]!["partial"]!.GetValue<bool>());
        Assert.Equal("2026-10-02", result["coverage"]!["last"]!.GetValue<string>());
    }

    [Fact]
    public void Behaviour_empty_returns_no_hits_without_miss()
    {
        var result = Replay.Call("search_debates", new JsonObject { ["query"] = "Bahninfrastruktur" }, empty: true);

        Assert.Empty(StructuredOf(result)["hits"]!.AsArray());
        Assert.Null(result.Meta);
    }

    [Fact]
    public void Documents_and_businesses_are_read_by_key()
    {
        var document = Replay.Call("get_document", new JsonObject { ["source_key"] = "transcript:1", ["language"] = "de" }, empty: false);
        var business = Replay.Call("get_business", new JsonObject { ["business_number"] = "23.055", ["speeches_limit"] = 1 }, empty: false);

        Assert.Equal("Volltext", StructuredOf(document)["text"]!.GetValue<string>());
        Assert.Single(StructuredOf(business)["speeches"]!.AsArray());
        Assert.Equal(2, StructuredOf(business)["speeches_total"]!.GetValue<int>());
        Assert.Null(document.Meta);
    }

    [Fact]
    public void Unknown_keys_are_misses_in_the_server_format()
    {
        var document = Replay.Call("get_document", new JsonObject { ["source_key"] = "transcript:9" }, empty: false);
        var french = Replay.Call("get_document", new JsonObject { ["source_key"] = "transcript:1", ["language"] = "fr" }, empty: false);
        var business = Replay.Call("get_business", new JsonObject { ["business_number"] = "24.001" }, empty: false);

        Assert.True(document.IsError);
        Assert.True(french.IsError);
        Assert.Null(StructuredOf(business)["business"]);
        Assert.All([document, french, business], result => Assert.True(result.Meta!.ContainsKey(McpFixtureFormat.FixtureMissMetaKey)));
    }

    [Fact]
    public void Replies_never_change_the_recording()
    {
        Replay.Call("get_document", new JsonObject { ["source_key"] = "transcript:9" }, empty: false);
        var again = Replay.Call("get_document", new JsonObject { ["source_key"] = "transcript:1" }, empty: false);

        Assert.Null(again.Meta);
        Assert.Null(Recorded[2].Result.Meta);
    }
}
