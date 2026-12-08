using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace Weibel.Architecture.Tests;

/// <summary>Design drafts of spec 003, task 0.2 (AK-1.1): two directions, three pages each, pictures on 1280 and 360 pixels.</summary>
public partial class DesignDraftTests
{
    private const string Folder = "docs/design/003";

    private static readonly string[] Directions = ["a-dossier", "b-arbeitsplatz"];

    private static readonly string[] Pages = ["neues-briefing", "freigabe", "briefings"];

    [GeneratedRegex(@"<(details|th|td|dl)\b[^>]*\bdata-technisch\b[^>]*>.*?</\1>", RegexOptions.Singleline)]
    private static partial Regex TechnicalArea();

    [GeneratedRegex(@"<article\b.*?</article>|<!--.*?-->|<title>.*?</title>", RegexOptions.Singleline)]
    private static partial Regex BriefingCommentOrTitle();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    /// <summary>Words of the blocklist (plan.md of spec 003, section 4) as whole words.</summary>
    [GeneratedRegex(@"\b(LLM|Trace|Tools?|Agent|CLI|Backend|MCP|Token|Lauf|Läufe|Run)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BlockedWord();

    /// <summary>A tag with an address on another server, with the name of the tag.</summary>
    [GeneratedRegex(@"<(?<tag>[a-z]+)\b[^>]*\b(?:src|href)\s*=\s*""https?://", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalAddress();

    public static TheoryData<string, string> AllPages() =>
        [.. Directions.SelectMany(direction => Pages.Select(page => (direction, page)))];

    [Theory]
    [MemberData(nameof(AllPages))]
    public void Every_page_has_its_pictures_on_1280_and_360_pixels(string direction, string page)
    {
        Assert.True(File.Exists(Repository.PathOf($"{Folder}/{direction}/{page}.html")), $"{direction}/{page}.html fehlt.");
        foreach (var width in new[] { 1280, 360 })
        {
            var picture = Repository.PathOf($"{Folder}/bilder/{direction}-{page}-{width}.png");
            Assert.True(File.Exists(picture), $"{Path.GetFileName(picture)} fehlt.");

            var header = new byte[24];
            using (var stream = File.OpenRead(picture))
            {
                stream.ReadExactly(header);
            }

            Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], header[..4]);
            Assert.Equal(width, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        }
    }

    [Theory]
    [MemberData(nameof(AllPages))]
    public void Pages_load_nothing_from_other_servers(string direction, string page)
    {
        var html = Repository.ReadText($"{Folder}/{direction}/{page}.html");

        // Links to sources and to the repository are fine; styles and fonts come from the folder, there are no scripts.
        Assert.All(ExternalAddress().Matches(html), match => Assert.Equal("a", match.Groups["tag"].Value));
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<link rel=\"stylesheet\" href=\"style.css\">", html, StringComparison.Ordinal);

        var css = Repository.ReadText($"{Folder}/{direction}/style.input.css");
        Assert.DoesNotMatch(@"url\(\s*[""']?https?:", css);
        Assert.DoesNotMatch(@"@import\s+(url\()?[""']?https?:", css);
    }

    [Theory]
    [MemberData(nameof(AllPages))]
    public void Pages_use_no_word_of_the_blocklist_outside_the_technical_details(string direction, string page)
    {
        var html = Repository.ReadText($"{Folder}/{direction}/{page}.html");
        var text = Tag().Replace(TechnicalArea().Replace(BriefingCommentOrTitle().Replace(html, " "), " "), " ");

        Assert.False(BlockedWord().IsMatch(text), $"Gesperrtes Wort: {BlockedWord().Match(text).Value}");
    }

    [Fact]
    public void The_fonts_come_with_their_licences()
    {
        foreach (var file in new[]
        {
            "InterVariable.woff2", "SourceSans3-Variable.woff2", "SourceSerif4-Variable.woff2", "SourceSerif4-Variable-Italic.woff2",
            "LICENSE-Inter.txt", "LICENSE-SourceSans3.md", "LICENSE-SourceSerif4.md",
        })
        {
            Assert.True(File.Exists(Repository.PathOf($"{Folder}/fonts/{file}")), $"fonts/{file} fehlt.");
        }

        foreach (var licence in Directory.GetFiles(Repository.PathOf($"{Folder}/fonts"), "LICENSE-*"))
        {
            Assert.Contains("SIL Open Font License, Version 1.1", File.ReadAllText(licence), StringComparison.Ordinal);
        }
    }
}
