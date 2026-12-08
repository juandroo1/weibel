using System.Text.RegularExpressions;

using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Weibel.Web.Tests;

/// <summary>
/// Words that belong only under «Technische Angaben» (plan.md of spec 003, section 4; AK-5.1). Checked on the rendered
/// text and the spoken labels, without the areas marked data-technisch and without the briefing itself, whose content
/// comes from the agents.
/// </summary>
public static partial class Blocklist
{
    [GeneratedRegex(@"\b(LLM|Trace|Tools?|Agent|CLI|Backend|MCP|Token|Lauf|Läufe|Run)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Word();

    /// <summary>The blocked words in the markup, in order; empty when the page keeps to the glossary.</summary>
    public static IReadOnlyList<string> Words(string markup)
    {
        var document = new HtmlParser().ParseDocument($"<body>{markup}</body>");
        foreach (var element in document.QuerySelectorAll("[data-technisch], article, title, script, style").ToList())
        {
            element.Remove();
        }

        // What a screen reader reads out counts as well: labels, alternatives and placeholders.
        var spoken = document.Body!.QuerySelectorAll("[aria-label], [alt], [placeholder], [title]")
            .SelectMany(element => new[] { "aria-label", "alt", "placeholder", "title" }.Select(element.GetAttribute))
            .OfType<string>();
        var text = string.Join(' ', document.Body.Descendants<IText>().Select(node => node.Data).Concat(spoken));
        return Word().Matches(text).Select(match => match.Value).ToList();
    }
}
