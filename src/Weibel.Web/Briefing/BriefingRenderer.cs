using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;

using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax.Inlines;

using Weibel.Agents.Review;

namespace Weibel.Web.Briefing;

/// <summary>A briefing as HTML, and the open defects whose sentence was not found in the text.</summary>
public sealed record RenderedBriefing(string Html, IReadOnlyList<ReviewIssue> Unmarked);

/// <summary>
/// Renders a briefing for the browser (spec 002, AK-3.1, AK-3.2, AK-3.7). The Markdown comes from tool results and an
/// LLM and is not trusted: raw HTML stays text, links are kept only for <c>http</c> and <c>https</c> (new tab,
/// <c>noopener noreferrer</c>), images only as their text, link titles are dropped. Source references <c>[n]</c> become
/// anchors on the entries under «Quellen», sentences with an open defect are marked with the defect next to them.
/// </summary>
/// <remarks>
/// References and marks travel through Markdig as characters of the private use area, which are removed from the
/// content first: so no content can produce them, and they never end up inside a URL (Markdig percent-encodes
/// URLs) or a title (dropped).
/// </remarks>
public static partial class BriefingRenderer
{
    private const char ReferenceStart = '\uE010';
    private const char ReferenceEnd = '\uE011';
    private const char MarkStart = '\uE000';
    private const char MarkStartEnd = '\uE001';
    private const char MarkEnd = '\uE002';
    private const char MarkEndEnd = '\uE003';

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().UseAutoLinks().Build();

    public static RenderedBriefing Render(string markdown, IReadOnlyList<ReviewIssue>? openIssues = null)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var text = PrivateUse().Replace(markdown, "");

        // Marks first: the sentences of the reviewer contain the references as written.
        List<ReviewIssue> unmarked = [];
        var marked = new List<(int Index, ReviewIssue Issue)>();
        foreach (var (issue, index) in (openIssues ?? []).Select((issue, index) => (issue, index)))
        {
            var found = Find(text, PrivateUse().Replace(issue.Sentence ?? "", "").Trim());
            if (found is not { } match || marked.Count > 0 && IsInsideMark(text, match.Index))
            {
                unmarked.Add(issue);
                continue;
            }

            text = text[..match.Index] + $"{MarkStart}{index}{MarkStartEnd}" + match.Value + $"{MarkEnd}{index}{MarkEndEnd}" + text[(match.Index + match.Length)..];
            marked.Add((index, issue));
        }

        text = Reference().Replace(text, match => $"{ReferenceStart}{match.Groups["n"].Value}{ReferenceEnd}");

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        renderer.ObjectRenderers.Replace<LinkInlineRenderer>(new SafeLinkRenderer());
        renderer.ObjectRenderers.Replace<AutolinkInlineRenderer>(new SafeAutolinkRenderer());
        renderer.Render(Markdown.Parse(text, Pipeline));
        writer.Flush();

        var html = writer.ToString();
        html = Sources(html, out var sources);
        html = ReferencePlaceholder().Replace(html, match =>
        {
            var n = match.Groups["n"].Value;
            return sources.Contains(n) ? $"<a href=\"#quelle-{n}\" class=\"quellenverweis\">[{n}]</a>" : $"[{n}]";
        });
        html = MarkStartPlaceholder().Replace(html, match =>
            $"<mark class=\"bg-amber-100 text-inherit\" aria-describedby=\"mangel-{match.Groups["i"].Value}\">");
        var issues = marked.ToDictionary(entry => entry.Index.ToString(CultureInfo.InvariantCulture), entry => entry.Issue);
        html = MarkEndPlaceholder().Replace(html, match => $"</mark>{Defect(match.Groups["i"].Value, issues[match.Groups["i"].Value])}");

        // A mark the Markdown structure split (e.g. across a list) would leave stray placeholders: never show them.
        return new RenderedBriefing(PrivateUse().Replace(html, ""), unmarked);
    }

    /// <summary>The defect next to its sentence: text only, encoded.</summary>
    private static string Defect(string index, ReviewIssue issue) =>
        $" <span id=\"mangel-{index}\" class=\"mangel rounded bg-amber-50 px-1 text-sm font-medium text-amber-950\">Mangel ({Severity(issue)}): {HtmlEncoder.Default.Encode(issue.Problem ?? "")}</span>";

    public static string Severity(ReviewIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.Severity == ReviewSeverity.Major ? "schwer" : "leicht";
    }

    /// <summary>
    /// The entries under the heading «Quellen» that start with a reference get <c>id="quelle-n"</c>; only those
    /// references become anchors.
    /// </summary>
    private static string Sources(string html, out HashSet<string> sources)
    {
        sources = [];
        var heading = html.IndexOf("<h2>Quellen</h2>", StringComparison.Ordinal);
        if (heading < 0)
        {
            return html;
        }

        var found = sources;
        var tail = SourceEntry().Replace(html[heading..], match =>
        {
            var n = match.Groups["n"].Value;
            if (!found.Add(n))
            {
                return match.Value;
            }

            return $"<li id=\"quelle-{n}\">{match.Groups["p"].Value}[{n}]";
        });
        return html[..heading] + tail;
    }

    /// <summary>
    /// The sentence in the text: as the reviewer quotes it, or with the source numbers the briefing puts before the
    /// closing punctuation («… Eisenbahnland [1].», see <c>BriefingMarkdown.Cite</c>).
    /// </summary>
    private static Match? Find(string text, string sentence)
    {
        if (sentence.Length == 0)
        {
            return null;
        }

        var (body, end) = sentence[^1] is '.' or '!' or '?' ? (sentence[..^1], sentence[^1..]) : (sentence, "");
        var match = Regex.Match(text, Regex.Escape(body) + @"(?: (?:\[\d{1,3}\])+)?" + Regex.Escape(end), RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? match : null;
    }

    /// <summary>Is <paramref name="at"/> between the placeholders of an earlier mark?</summary>
    private static bool IsInsideMark(string text, int at)
    {
        var open = text.LastIndexOf(MarkStart, at);
        return open >= 0 && text.IndexOf(MarkEnd, open) is var close && (close < 0 || close > at);
    }

    [GeneratedRegex(@"[\uE000-\uF8FF]")]
    private static partial Regex PrivateUse();

    /// <summary><c>[12]</c>, not a link (<c>[12](…)</c>) or a link definition (<c>[12]:</c>).</summary>
    [GeneratedRegex(@"\[(?<n>\d{1,3})\](?![(:])")]
    private static partial Regex Reference();

    [GeneratedRegex(@"\uE010(?<n>\d{1,3})\uE011")]
    private static partial Regex ReferencePlaceholder();

    [GeneratedRegex(@"<li>(?<p><p>)?\uE010(?<n>\d{1,3})\uE011")]
    private static partial Regex SourceEntry();

    [GeneratedRegex(@"\uE000(?<i>\d+)\uE001")]
    private static partial Regex MarkStartPlaceholder();

    [GeneratedRegex(@"\uE002(?<i>\d+)\uE003")]
    private static partial Regex MarkEndPlaceholder();

    /// <summary>A link with <c>http</c> or <c>https</c> opens in a new tab; any other link and every image is its text.</summary>
    private sealed class SafeLinkRenderer : LinkInlineRenderer
    {
        protected override void Write(HtmlRenderer renderer, LinkInline link)
        {
            if (!link.IsImage && IsWebUrl(link.GetDynamicUrl?.Invoke() ?? link.Url))
            {
                renderer.Write("<a href=\"").WriteEscapeUrl(link.GetDynamicUrl?.Invoke() ?? link.Url).Write("\" target=\"_blank\" rel=\"noopener noreferrer\">");
                renderer.WriteChildren(link);
                renderer.Write("</a>");
                return;
            }

            renderer.WriteChildren(link);
        }
    }

    private sealed class SafeAutolinkRenderer : AutolinkInlineRenderer
    {
        protected override void Write(HtmlRenderer renderer, AutolinkInline link)
        {
            if (!link.IsEmail && IsWebUrl(link.Url))
            {
                renderer.Write("<a href=\"").WriteEscapeUrl(link.Url).Write("\" target=\"_blank\" rel=\"noopener noreferrer\">");
                renderer.WriteEscape(link.Url);
                renderer.Write("</a>");
                return;
            }

            renderer.WriteEscape(link.Url);
        }
    }

    internal static bool IsWebUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
