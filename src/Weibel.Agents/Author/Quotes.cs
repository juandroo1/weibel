using System.Text;
using System.Text.RegularExpressions;

namespace Weibel.Agents.Author;

/// <summary>
/// Literal quotes in «» and whether they occur in a source text (AK-5.1). Compared after normalising case, white
/// space, quotation marks, apostrophes and dashes and removing soft hyphens.
/// </summary>
public static partial class Quotes
{
    public static IReadOnlyList<string> In(string sentence) =>
        [.. Quoted().Matches(sentence ?? "").Select(match => match.Groups[1].Value.Trim()).Where(quote => quote.Length > 0)];

    public static bool Found(string quote, IEnumerable<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var needle = Normalize(quote);
        return needle.Length > 0 && texts.Any(text => Normalize(text).Contains(needle, StringComparison.Ordinal));
    }

    public static string Normalize(string text)
    {
        var builder = new StringBuilder((text ?? "").Length);
        foreach (var character in text ?? "")
        {
            builder.Append(character switch
            {
                '­' => "",
                '’' or '‘' or '`' or '´' or 'ʼ' => "'",
                '“' or '”' or '„' or '"' or '«' or '»' or '‹' or '›' => "\"",
                '–' or '—' or '‐' or '‑' or '−' => "-",
                _ => char.ToLowerInvariant(character).ToString(),
            });
        }

        return Whitespace().Replace(builder.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"«([^«»]+)»")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
