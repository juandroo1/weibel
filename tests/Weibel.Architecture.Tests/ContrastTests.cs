using System.Globalization;
using System.Text.RegularExpressions;

namespace Weibel.Architecture.Tests;

/// <summary>
/// Contrast of the design foundation (spec 003, task 0.3, AK-1.2): every pair of colours in the table of
/// docs/gestaltung-003.md is computed from the values in @theme of Styles/app.css, after WCAG 2.2.
/// </summary>
public partial class ContrastTests
{
    private const string Document = "docs/gestaltung-003.md";

    private const string StyleSheet = "src/Weibel.Web/Styles/app.css";

    [GeneratedRegex(@"--color-(?<name>[a-z-]+):\s*(?<value>#[0-9a-f]{6});")]
    private static partial Regex ThemeColour();

    [GeneratedRegex(@"^\| `(?<fore>[a-z-]+)` \| `(?<back>[a-z-]+)` \| (?<use>[^|]+) \| (?<ratio>\d+\.\d{2}):1 \| (?<minimum>\d+(\.\d+)?):1 \|$", RegexOptions.Multiline)]
    private static partial Regex ContrastRow();

    [GeneratedRegex(@"\b(?:bg|text|border|outline|ring|divide|from|to|via|fill|stroke|decoration)-accent-\d+\b")]
    private static partial Regex OldAccent();

    private static IReadOnlyDictionary<string, string> Theme()
    {
        var css = Repository.ReadText(StyleSheet);
        var theme = css[css.IndexOf("@theme {", StringComparison.Ordinal)..];
        theme = theme[..theme.IndexOf('}', StringComparison.Ordinal)];
        var colours = ThemeColour().Matches(theme).ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value);
        colours["white"] = "#ffffff";
        return colours;
    }

    private static IReadOnlyList<Match> Rows() => ContrastRow().Matches(Repository.ReadText(Document)).ToList();

    [Fact]
    public void Every_pair_in_the_table_meets_its_minimum_and_the_value_written_there()
    {
        var theme = Theme();
        var rows = Rows();
        Assert.True(rows.Count >= 20, $"Nur {rows.Count} Zeilen in der Kontrasttabelle gefunden.");

        Assert.All(rows, row =>
        {
            var fore = row.Groups["fore"].Value;
            var back = row.Groups["back"].Value;
            Assert.True(theme.ContainsKey(fore), $"{fore} fehlt in @theme.");
            Assert.True(theme.ContainsKey(back), $"{back} fehlt in @theme.");

            var ratio = Ratio(theme[fore], theme[back]);
            var minimum = double.Parse(row.Groups["minimum"].Value, CultureInfo.InvariantCulture);
            var written = double.Parse(row.Groups["ratio"].Value, CultureInfo.InvariantCulture);

            Assert.True(minimum is 3 or 4.5, $"Mindestwert {minimum} ist weder 3 noch 4.5.");
            Assert.True(ratio >= minimum, $"{fore} auf {back}: {ratio:F2}:1 liegt unter {minimum}:1 ({row.Groups["use"].Value}).");
            Assert.True(Math.Abs(Math.Round(ratio, 2) - written) < 0.005, $"{fore} auf {back}: gerechnet {ratio:F2}:1, in der Tabelle {written:F2}:1.");
        });
    }

    [Fact]
    public void Every_colour_of_the_theme_is_documented()
    {
        var document = Repository.ReadText(Document);

        Assert.All(Theme().Keys.Where(name => name != "white"), name => Assert.Contains($"`{name}`", document, StringComparison.Ordinal));
    }

    [Fact]
    public void The_text_colours_of_the_theme_are_in_the_table()
    {
        var foreground = Rows().Select(row => row.Groups["fore"].Value).ToHashSet(StringComparer.Ordinal);

        Assert.All(["ink", "muted", "accent", "accent-strong", "ok", "warn", "error", "edge", "white"], name => Assert.Contains(name, foreground));
    }

    [Fact]
    public void No_component_uses_the_red_accent_of_spec_002_any_more()
    {
        var components = Directory.EnumerateFiles(Repository.PathOf("src/Weibel.Web"), "*.razor", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Repository.PathOf("src/Weibel.Web"), "*.cs", SearchOption.AllDirectories))
            .Append(Repository.PathOf(StyleSheet))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        Assert.All(components, path => Assert.False(OldAccent().IsMatch(File.ReadAllText(path)), $"{Path.GetFileName(path)}: {OldAccent().Match(File.ReadAllText(path)).Value}"));
    }

    [Theory]
    [InlineData("#000000", "#ffffff", 21.0)]
    [InlineData("#ffffff", "#ffffff", 1.0)]
    [InlineData("#767676", "#ffffff", 4.54)]
    public void The_ratio_follows_wcag(string fore, string back, double expected) =>
        Assert.Equal(expected, Math.Round(Ratio(fore, back), 2));

    /// <summary>Contrast ratio after WCAG 2.2: (L1 + 0.05) / (L2 + 0.05) with the relative luminance of sRGB.</summary>
    private static double Ratio(string fore, string back)
    {
        var (lighter, darker) = (Luminance(fore), Luminance(back)) is var (a, b) && a >= b ? (a, b) : (b, a);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int offset)
        {
            var value = int.Parse(hex.AsSpan(1 + offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(0)) + (0.7152 * Channel(2)) + (0.0722 * Channel(4));
    }
}
