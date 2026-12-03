namespace Weibel.Architecture.Tests;

/// <summary>Central, pinned package versions (CLAUDE.md, Code-Konventionen; plan.md, section 2).</summary>
public class PackageTests
{
    private static IReadOnlyDictionary<string, string> CentralVersions() =>
        Repository.ReadXml("Directory.Packages.props")
            .Descendants("PackageVersion")
            .ToDictionary(
                package => package.Attribute("Include")!.Value,
                package => package.Attribute("Version")!.Value,
                StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Versions_are_managed_centrally()
    {
        var enabled = Repository.ReadXml("Directory.Packages.props")
            .Descendants("ManagePackageVersionsCentrally").Single().Value;

        Assert.Equal("true", enabled);
    }

    [Fact]
    public void Projects_reference_packages_without_a_version()
    {
        foreach (var project in Repository.ProjectFiles().Append("tests/Directory.Build.props"))
        {
            var withVersion = Repository.ReadXml(project).Descendants("PackageReference")
                .Where(reference => reference.Attribute("Version") is not null || reference.Attribute("VersionOverride") is not null)
                .Select(reference => reference.Attribute("Include")!.Value);

            Assert.True(!withVersion.Any(), $"{project} sets a version for {string.Join(", ", withVersion)}");
        }
    }

    [Fact]
    public void Versions_are_exact_and_stable()
    {
        Assert.All(CentralVersions(), package =>
            Assert.Matches(@"^\d+\.\d+\.\d+$", package.Value));
    }

    [Fact]
    public void Anthropic_is_never_referenced_directly()
    {
        Assert.DoesNotContain("Anthropic", CentralVersions().Keys, StringComparer.OrdinalIgnoreCase);

        foreach (var project in Repository.ProjectFiles())
        {
            var references = Repository.ReadXml(project).Descendants("PackageReference")
                .Select(reference => reference.Attribute("Include")!.Value);

            Assert.DoesNotContain("Anthropic", references, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("Microsoft.Agents.AI", "1.28.0")]
    [InlineData("Microsoft.Agents.AI.Workflows", "1.28.0")]
    [InlineData("Microsoft.Agents.AI.Anthropic", "1.28.0")]
    [InlineData("ModelContextProtocol", "2.4.0")]
    [InlineData("ModelContextProtocol.AspNetCore", "2.4.0")]
    public void Framework_and_sdk_versions_match_the_plan(string package, string version)
    {
        Assert.Equal(version, CentralVersions()[package]);
    }
}
