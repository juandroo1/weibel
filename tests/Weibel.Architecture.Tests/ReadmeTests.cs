using System.Text.RegularExpressions;

namespace Weibel.Architecture.Tests;

/// <summary>README as the portfolio page of Tasks 5.1 and 5.2 and of spec 002, task 3.1: required sections, diagrams, demos and working links.</summary>
public partial class ReadmeTests
{
    private static readonly string[] Documents = ["README.md", "docs/beispiel-briefing.md", "docs/modellvergleich-004.md"];

    [GeneratedRegex(@"!?\[[^\]]*\]\(([^)\s]+)\)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"^#{1,6} (.+)$", RegexOptions.Multiline)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"```.*?```", RegexOptions.Singleline)]
    private static partial Regex CodeBlockPattern();

    private static IEnumerable<string> Links(string text) =>
        LinkPattern().Matches(CodeBlockPattern().Replace(text, "")).Select(match => match.Groups[1].Value);

    /// <summary>The anchor GitHub gives a heading: lower case, without punctuation, spaces as hyphens.</summary>
    private static string Anchor(string heading) =>
        new string([.. heading.Trim().ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')]).Replace(' ', '-');

    public static TheoryData<string> DocumentNames() => [.. Documents];

    [Theory]
    [MemberData(nameof(DocumentNames))]
    public void Relative_links_and_images_point_to_existing_files(string document)
    {
        var folder = Path.GetDirectoryName(Repository.PathOf(document))!;
        var missing = Links(Repository.ReadText(document))
            .Where(link => !link.StartsWith("http://", StringComparison.Ordinal)
                && !link.StartsWith("https://", StringComparison.Ordinal)
                && !link.StartsWith('#'))
            .Select(link => link.Split('#')[0])
            .Where(path => !File.Exists(Path.Combine(folder, path)) && !Directory.Exists(Path.Combine(folder, path)))
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void Anchors_point_to_headings_of_the_readme()
    {
        var text = Repository.ReadText("README.md");
        var anchors = HeadingPattern().Matches(CodeBlockPattern().Replace(text, ""))
            .Select(match => Anchor(match.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);

        var missing = Links(text).Where(link => link.StartsWith('#')).Select(link => link[1..]).Where(anchor => !anchors.Contains(anchor)).ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void Readme_has_the_sections_of_task_5_1()
    {
        var text = Repository.ReadText("README.md");

        foreach (var heading in new[]
        {
            "## Leitfrage und Antwort", "## Ergebnisse", "## Beispiel-Briefing", "## Architektur", "## Workflow",
            "## Guardrails", "## Traces", "## Parlament-RAG und Perron", "## Bekannte Grenzen", "## Arbeitsweise",
        })
        {
            Assert.Contains($"\n{heading}\n", text, StringComparison.Ordinal);
        }

        Assert.True(text.Split("```mermaid").Length - 1 >= 2, "Architektur- und Workflow-Diagramm als Mermaid");
        Assert.Contains("](docs/images/aspire-trace.png)", text, StringComparison.Ordinal);
        Assert.Contains("](docs/beispiel-briefing.md)", text, StringComparison.Ordinal);
        Assert.Contains("https://github.com/juandroo1/Parlament-RAG", text, StringComparison.Ordinal);
        Assert.Contains("https://github.com/juandroo1/perron", text, StringComparison.Ordinal);
        Assert.Contains("](specs/001-weibel/spec.md)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Readme_shows_the_demo_of_task_5_2()
    {
        const string Gif = "docs/images/weibel-demo.gif";
        var text = Repository.ReadText("README.md");

        Assert.Contains($"]({Gif})", text, StringComparison.Ordinal);
        Assert.Contains("](docs/demo.tape)", text, StringComparison.Ordinal);
        Assert.Contains($"Output {Gif}", Repository.ReadText("docs/demo.tape"), StringComparison.Ordinal);

        var gif = new FileInfo(Repository.PathOf(Gif));
        Assert.True(gif.Length <= 10 * 1024 * 1024, $"{Gif} ist {gif.Length} Bytes gross, erlaubt sind höchstens 10 MB.");
        using var stream = gif.OpenRead();
        var header = new byte[6];
        stream.ReadExactly(header);
        Assert.Equal("GIF89a"u8.ToArray(), header);
    }

    [Fact]
    public void Readme_shows_the_web_ui_of_spec_002_and_003()
    {
        // Spec 002, task 3.1: section with a GIF of a run in the browser and screenshots of form, progress and approval;
        // spec 003, task 3.1: new pictures, also of the result and the overview, and the references to spec 003.
        const string Gif = "docs/images/web-demo.gif";
        var text = Repository.ReadText("README.md");

        Assert.Contains("\n## Web-UI\n", text, StringComparison.Ordinal);
        Assert.Contains("](specs/002-web-ui/spec.md)", text, StringComparison.Ordinal);
        Assert.Contains("](specs/003-gestaltung/spec.md)", text, StringComparison.Ordinal);
        Assert.Contains("](docs/gestaltung-003.md)", text, StringComparison.Ordinal);
        Assert.Contains("dotnet run --project src/Weibel.Web", text, StringComparison.Ordinal);
        foreach (var image in new[] { Gif, "docs/images/web-formular.png", "docs/images/web-fortschritt.png", "docs/images/web-freigabe.png", "docs/images/web-ergebnis.png", "docs/images/web-briefings.png" })
        {
            Assert.Contains($"]({image})", text, StringComparison.Ordinal);
        }

        var gif = new FileInfo(Repository.PathOf(Gif));
        Assert.True(gif.Length <= 10 * 1024 * 1024, $"{Gif} ist {gif.Length} Bytes gross, erlaubt sind höchstens 10 MB.");
        using var stream = gif.OpenRead();
        var header = new byte[6];
        stream.ReadExactly(header);
        Assert.Equal("GIF89a"u8.ToArray(), header);
    }

    [Fact]
    public void Readme_shows_the_accounts_of_spec_004()
    {
        // Spec 004, task 3.1: section with pictures, modes, the model comparison and the backup of the data folder.
        var text = Repository.ReadText("README.md");

        Assert.Contains("\n## Konten und eigener Schlüssel\n", text, StringComparison.Ordinal);
        Assert.Contains("](specs/004-konten/spec.md)", text, StringComparison.Ordinal);
        Assert.Contains("](docs/modellvergleich-004.md)", text, StringComparison.Ordinal);
        foreach (var image in new[] { "docs/images/web-konto.png", "docs/images/web-verwaltung.png", "docs/images/web-zwei-faktor.png", "docs/images/web-anmelden.png" })
        {
            Assert.Contains($"]({image})", text, StringComparison.Ordinal);
        }

        var section = text[text.IndexOf("**Sicherung des Datenordners:**", StringComparison.Ordinal)..];
        Assert.Contains("`weibel.db`", section, StringComparison.Ordinal);
        Assert.Contains("`keys/`", section, StringComparison.Ordinal);
        Assert.Contains("weibel_weibel-data:/data", section, StringComparison.Ordinal);
    }

    [Fact]
    public void Readme_has_no_interim_status_left()
    {
        var text = Repository.ReadText("README.md");

        Assert.DoesNotContain("Zwischenstand", text, StringComparison.Ordinal);
        Assert.DoesNotContain("im Aufbau", text, StringComparison.Ordinal);
        Assert.DoesNotContain("folgen, sobald", text, StringComparison.Ordinal);
    }
}
