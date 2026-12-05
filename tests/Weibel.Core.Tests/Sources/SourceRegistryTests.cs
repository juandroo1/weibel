using System.Text.Json;

using Weibel.Core.Sources;

namespace Weibel.Core.Tests.Sources;

/// <summary>Sources retrieved in a run (AK-2.2) and the coverage of the corpus (AK-4.5).</summary>
public class SourceRegistryTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void Search_hits_are_sources_with_their_section()
    {
        var registry = new SourceRegistry();

        SourceCollectingTool.Collect("search_debates", Json("""
            { "hits": [
                { "source_key": "transcript:1", "language": "de", "source_type": "transcript", "title": "23.055", "speaker_name": "Roth David",
                  "speaker_function": "BR-M", "parl_group": "S", "council": "NR", "date": "2024-02-26", "business_numbers": ["23.055"], "text": "Abschnitt A", "url": "https://x/1" },
                { "source_key": "transcript:1", "language": "de", "text": "Abschnitt B" },
                { "source_key": "transcript:2", "language": "fr", "text": "  " } ],
              "coverage": { "first": "2019-12-02", "last": "2026-10-02", "partial": false }, "out_of_range": false }
            """), registry);

        var source = Assert.Single(registry.All);
        Assert.Equal(new SourceId("transcript:1", "de"), source.Id);
        Assert.Equal(("Roth David", "S", "NR", new DateOnly(2024, 2, 26)), (source.SpeakerName, source.ParlGroup, source.Council, source.Date));
        Assert.Equal("BR-M", source.SpeakerFunction);
        Assert.Equal(["23.055"], source.BusinessNumbers);
        Assert.Equal(["Abschnitt A", "Abschnitt B"], source.Texts);
        Assert.Equal(new Coverage(new DateOnly(2019, 12, 2), new DateOnly(2026, 10, 2), false), registry.Coverage);
    }

    [Fact]
    public void Business_text_counts_but_listed_speeches_do_not()
    {
        var registry = new SourceRegistry();

        SourceCollectingTool.Collect("get_business", Json("""
            { "business": { "source_key": "business:20230055", "language": "de", "business_number": "23.055", "title": "Ausbauschritt",
                            "text": "Botschaft", "submission_date": "2023-08-16", "url": "https://x/b" },
              "speeches": [ { "source_key": "transcript:1", "language": "de", "speaker_name": "Roth David" } ],
              "speeches_total": 1, "coverage": null }
            """), registry);

        var source = Assert.Single(registry.All);
        Assert.Equal(new SourceId("business:20230055", "de"), source.Id);
        Assert.Equal("business", source.SourceType);
        Assert.Equal(["23.055"], source.BusinessNumbers);
        Assert.Equal(new DateOnly(2023, 8, 16), source.Date);
        Assert.Null(registry.Coverage);
    }

    [Fact]
    public void A_document_read_later_counts()
    {
        var registry = new SourceRegistry();

        SourceCollectingTool.Collect("get_document", Json("""{ "source_key": "transcript:1", "language": "de", "source_type": "transcript", "text": "Ganzes Votum" }"""), registry);

        Assert.Equal(["Ganzes Votum"], Assert.Single(registry.All).Texts);
    }

    [Fact]
    public void Coverage_is_the_union_of_all_reports()
    {
        var registry = new SourceRegistry();

        registry.AddCoverage(new Coverage(new DateOnly(2020, 1, 1), new DateOnly(2026, 10, 2), false));
        registry.AddCoverage(new Coverage(new DateOnly(2019, 12, 2), new DateOnly(2025, 1, 1), true));

        Assert.Equal(new Coverage(new DateOnly(2019, 12, 2), new DateOnly(2026, 10, 2), true), registry.Coverage);
    }

    [Theory]
    [InlineData("transcript:333119@de", "transcript:333119", "de")]
    [InlineData(" business:20230055@fr ", "business:20230055", "fr")]
    public void Source_ids_parse(string value, string key, string language)
    {
        Assert.True(SourceId.TryParse(value, out var id));
        Assert.Equal(new SourceId(key, language), id);
        Assert.Equal($"{key}@{language}", id.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("transcript:1")]
    [InlineData("@de")]
    [InlineData("transcript:1@")]
    public void Malformed_source_ids_are_rejected(string? value)
    {
        Assert.False(SourceId.TryParse(value, out _));
    }

    [Fact]
    public void A_snapshot_restores_sources_and_coverage_in_a_new_registry()
    {
        var registry = new SourceRegistry();
        var id = new SourceId("transcript:1", "de");
        registry.Add(new RetrievedSource(id, "transcript", null, "Roth David", "S", "NR", new DateOnly(2024, 2, 26), [], "https://x", ["Erster Text"]));
        registry.Add(new RetrievedSource(id, "transcript", null, "Roth David", "S", "NR", new DateOnly(2024, 2, 26), [], "https://x", ["Zweiter Text"]));
        registry.AddCoverage(new Coverage(new DateOnly(2019, 12, 2), new DateOnly(2026, 10, 2), false));

        var restored = new SourceRegistry();
        restored.Restore(registry.Snapshot());

        Assert.True(restored.TryGet(id, out var source));
        Assert.Equal(["Erster Text", "Zweiter Text"], source.Texts);
        Assert.Equal(id, restored.Resolve("transcript:1"));
        Assert.Equal(registry.Coverage, restored.Coverage);
    }
}
