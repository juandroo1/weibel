using System.Text.RegularExpressions;

namespace Weibel.Architecture.Tests;

/// <summary>
/// The security review of spec 004, task 2.1 (AK-9.1): docs/sicherheit-004.md covers every area of the checklist in
/// plan.md, section 9, and every test it names exists.
/// </summary>
public partial class SecurityReviewTests
{
    private const string Document = "docs/sicherheit-004.md";

    [GeneratedRegex(@"`([A-Z][A-Za-z]+Tests)\.([A-Za-z0-9_]+)`")]
    private static partial Regex TestName();

    [GeneratedRegex(@"^\| ([^|]+?) \| [^|]+ \| [^|]+ \|$", RegexOptions.Multiline)]
    private static partial Regex Row();

    private static HashSet<string> Areas(string text) => Row().Matches(text)
        .Select(match => match.Groups[1].Value.Trim())
        .Where(area => area is not "Bereich" && !area.StartsWith("---", StringComparison.Ordinal))
        .ToHashSet();

    [Fact]
    public void Every_area_of_the_checklist_is_in_the_review()
    {
        var plan = Repository.ReadText("specs/004-konten/plan.md");
        var section = plan[plan.IndexOf("## 9. Sicherheit", StringComparison.Ordinal)..plan.IndexOf("## 10.", StringComparison.Ordinal)];
        var checklist = Areas(section);

        Assert.NotEmpty(checklist);
        Assert.Subset<string>(Areas(Repository.ReadText(Document)), checklist);
    }

    [Fact]
    public void Every_named_test_exists()
    {
        var sources = Directory.EnumerateFiles(Repository.PathOf("tests/Weibel.Web.Tests"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToList();
        var names = TestName().Matches(Repository.ReadText(Document)).Select(match => (Class: match.Groups[1].Value, Method: match.Groups[2].Value)).Distinct().ToList();

        Assert.True(names.Count >= 20, $"{Document} nennt nur {names.Count} Tests.");
        Assert.All(names, name => Assert.Contains(sources, source =>
            Regex.IsMatch(source, $@"class {name.Class}\b") && Regex.IsMatch(source, $@"\b(Task|void) {name.Method}\(")));
    }
}
