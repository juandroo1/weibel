using System.Xml.Linq;

namespace Weibel.Architecture.Tests;

/// <summary>Projects and their layering as described in CLAUDE.md (section Projektstruktur).</summary>
public class ProjectStructureTests
{
    // Allowed direct references per project. Layers only point inwards: Core has no Weibel dependency,
    // the mocks know nothing about agents or the workflow.
    public static TheoryData<string, string[]> Layers => new()
    {
        { "Weibel.Core", [] },
        { "Weibel.Agents", ["Weibel.Core"] },
        { "Weibel.Workflow", ["Weibel.Agents", "Weibel.Core"] },
        { "Weibel.Cli", ["Weibel.Core", "Weibel.Workflow"] },
        { "Weibel.Evals", ["Weibel.Agents", "Weibel.Core", "Weibel.Workflow"] },
        { "Weibel.Mocks", ["Weibel.Core"] },
        { "Weibel.Web", ["Weibel.Core", "Weibel.Workflow"] },
    };

    [Theory]
    [MemberData(nameof(Layers))]
    public void Project_references_follow_the_layers(string project, string[] allowed)
    {
        var references = Repository.ProjectReferences(project);

        Assert.Subset(allowed.ToHashSet(StringComparer.Ordinal), references.ToHashSet(StringComparer.Ordinal));
    }

    [Fact]
    public void Source_projects_are_exactly_the_ones_from_claude_md()
    {
        var sourceProjects = Repository.ProjectFiles()
            .Where(path => path.StartsWith("src/", StringComparison.Ordinal))
            .Select(Path.GetFileNameWithoutExtension);

        Assert.Equal(Layers.Select(row => row.Data.Item1).Order(StringComparer.Ordinal), sourceProjects);
    }

    [Fact]
    public void Every_project_is_in_the_solution()
    {
        var inSolution = Repository.ReadXml("Weibel.slnx")
            .Descendants("Project")
            .Select(project => project.Attribute("Path")!.Value)
            .Order(StringComparer.Ordinal);

        Assert.Equal(Repository.ProjectFiles(), inSolution);
    }

    [Fact]
    public void Test_projects_follow_the_naming_convention()
    {
        var testProjects = Repository.ProjectFiles().Where(path => path.StartsWith("tests/", StringComparison.Ordinal));

        Assert.All(testProjects, path => Assert.Matches(@"^tests/Weibel\.[A-Za-z]+\.Tests/Weibel\.[A-Za-z]+\.Tests\.csproj$", path));
    }

    [Fact]
    public void Build_settings_enforce_nullable_and_warnings_as_errors()
    {
        var properties = Repository.ReadXml("Directory.Build.props").Descendants("PropertyGroup").Elements()
            .ToDictionary(element => element.Name.LocalName, element => element.Value, StringComparer.Ordinal);

        Assert.Equal("net10.0", properties["TargetFramework"]);
        Assert.Equal("enable", properties["Nullable"]);
        Assert.Equal("true", properties["TreatWarningsAsErrors"]);
        Assert.Equal("true", properties["EnforceCodeStyleInBuild"]);
    }

    [Fact]
    public void Projects_do_not_override_the_central_build_settings()
    {
        string[] centralSettings = ["TargetFramework", "Nullable", "TreatWarningsAsErrors", "WarningsNotAsErrors", "NoWarn"];

        foreach (var project in Repository.ProjectFiles())
        {
            var overridden = Repository.ReadXml(project).Descendants()
                .Select(element => element.Name.LocalName)
                .Intersect(centralSettings, StringComparer.Ordinal);

            Assert.True(!overridden.Any(), $"{project} overrides {string.Join(", ", overridden)}");
        }
    }

    [Fact]
    public void Sdk_is_pinned_in_global_json()
    {
        var sdk = System.Text.Json.JsonDocument.Parse(Repository.ReadText("global.json")).RootElement.GetProperty("sdk");

        Assert.StartsWith("10.0.", sdk.GetProperty("version").GetString(), StringComparison.Ordinal);
        Assert.Equal("latestPatch", sdk.GetProperty("rollForward").GetString());
    }
}
