using System.Text.Json;
using System.Text.RegularExpressions;

namespace Weibel.Architecture.Tests;

/// <summary>
/// The model comparison of spec 004, task 0.1 (plan.md, section 8): the document names the three selectable
/// models and links one result of the smoke suite for each, run with that model in every role.
/// </summary>
public partial class ModelComparisonTests
{
    private const string Document = "docs/modellvergleich-004.md";

    public static TheoryData<string> Models() => ["claude-haiku-5-5", "claude-sonnet-5-5", "claude-opus-5-5"];

    [GeneratedRegex(@"\]\((\.\./evals/results/[^)\s]+/results\.json)\)")]
    private static partial Regex ResultLink();

    private static IEnumerable<(string Path, JsonElement Root)> LinkedResults()
    {
        var folder = Path.GetDirectoryName(Repository.PathOf(Document))!;
        foreach (var link in ResultLink().Matches(Repository.ReadText(Document)).Select(match => match.Groups[1].Value).Distinct())
        {
            var path = Path.GetFullPath(Path.Combine(folder, link));
            Assert.True(File.Exists(path), $"{Document} verlinkt {link}, die Datei fehlt.");
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            yield return (link, json.RootElement.Clone());
        }
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void Every_model_has_a_linked_smoke_result_with_that_model_in_all_roles(string model)
    {
        Assert.Contains(model, Repository.ReadText(Document), StringComparison.Ordinal);

        var matching = LinkedResults().Where(result =>
        {
            var models = result.Root.GetProperty("models");
            return new[] { "research", "travel", "author", "reviewer" }.All(role => models.GetProperty(role).GetString() == model);
        }).ToList();

        Assert.NotEmpty(matching);
        Assert.All(matching, result =>
        {
            Assert.Equal("smoke", result.Root.GetProperty("suite").GetString());
            Assert.Equal("recorded", result.Root.GetProperty("mode").GetString());
            Assert.Equal("workflow", result.Root.GetProperty("variant").GetString());
        });
    }
}
