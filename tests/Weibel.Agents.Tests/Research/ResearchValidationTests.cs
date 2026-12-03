using Weibel.Agents.Research;
using Weibel.Core.Sources;

namespace Weibel.Agents.Tests.Research;

/// <summary>Deterministic check of the agent's answer (AK-2.2, AK-2.3).</summary>
public class ResearchValidationTests
{
    private static SourceRegistry Registry(params string[] ids)
    {
        var registry = new SourceRegistry();
        foreach (var id in ids)
        {
            SourceId.TryParse(id, out var sourceId);
            registry.Add(new RetrievedSource(sourceId!, "transcript", null, null, null, null, null, [], null, ["Text"]));
        }

        return registry;
    }

    private static ResearchFindings Validate(SourceRegistry registry, params ResearchClaim[] claims) =>
        ResearchAgent.Validate(new ResearchAnswer(claims, []), registry, []);

    [Fact]
    public void Id_without_language_is_resolved_when_unambiguous()
    {
        var result = Validate(Registry("transcript:1@de"), new ResearchClaim("A", ["transcript:1"]));

        Assert.Equal([new SourceId("transcript:1", "de")], Assert.Single(result.Findings).SourceIds);
    }

    [Fact]
    public void Id_without_language_is_dropped_when_read_in_two_languages()
    {
        var result = Validate(Registry("business:7@de", "business:7@fr", "transcript:1@de"), new ResearchClaim("A", ["business:7", "transcript:1@de"]));

        Assert.Equal([new SourceId("transcript:1", "de")], Assert.Single(result.Findings).SourceIds);
        Assert.Equal(["business:7"], result.DroppedSourceIds);
    }

    [Fact]
    public void Language_must_match_the_text_read()
    {
        var result = Validate(Registry("transcript:1@de"), new ResearchClaim("A", ["transcript:1@fr"]));

        Assert.Empty(result.Findings);
        Assert.Equal("keine in diesem Lauf abgerufene Quelle", Assert.Single(result.RejectedFindings).Reason);
    }

    [Fact]
    public void Duplicates_and_whitespace_are_cleaned()
    {
        var result = ResearchAgent.Validate(
            new ResearchAnswer([new ResearchClaim("  A  ", [" transcript:1@de ", "transcript:1@de"]), new ResearchClaim(" ", ["transcript:1@de"])], [" Lücke ", "Lücke", ""]),
            Registry("transcript:1@de"),
            []);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("A", finding.Claim);
        Assert.Single(finding.SourceIds);
        Assert.Equal("leere Aussage", Assert.Single(result.RejectedFindings).Reason);
        Assert.Equal(["Lücke"], result.Gaps);
    }

    [Fact]
    public void Coverage_comes_from_the_tools_not_the_model()
    {
        var registry = Registry("transcript:1@de");
        registry.AddCoverage(new Coverage(new DateOnly(2019, 12, 2), new DateOnly(2026, 10, 2), false));

        Assert.Equal(new DateOnly(2026, 10, 2), Validate(registry, new ResearchClaim("A", ["transcript:1@de"])).Coverage!.Last);
        Assert.Null(Validate(Registry(), new ResearchClaim("A", ["x"])).Coverage);
    }
}
