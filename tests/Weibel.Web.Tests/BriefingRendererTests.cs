using AngleSharp.Dom;
using AngleSharp.Html.Parser;

using Weibel.Agents.Review;
using Weibel.Tests.Shared;
using Weibel.Web.Briefing;

namespace Weibel.Web.Tests;

/// <summary>Safe and readable briefing in the browser (spec 002, AK-3.1, AK-3.2, AK-3.7).</summary>
public sealed class BriefingRendererTests
{
    private const string Briefing = """
        # Briefing: Ausbau Bahninfrastruktur

        Termin: 08.12.2026 10:00, Bundeshaus, Bern

        ## Worum geht es

        Der Bundesrat beantragt 16,4 Milliarden Franken [1]. Der Nationalrat stimmte am 26.02.2024 zu [2]. Eine Stimme ohne Quelle [7].

        ## Anreise

        **Empfehlung:** ab 08.12.2026 09:01 Muri bei Bern, an 09:14 Bern

        - S 7: Muri bei Bern 09:01 → Bern 09:14

        ## Quellen

        - [1] 23.055 Ausbau Bahninfrastruktur, https://www.parlament.ch/de/ratsbetrieb/suche-curia-vista/geschaeft?AffairId=20230055
        - [2] Roth David (S), Nationalrat, 26.02.2024, https://www.parlament.ch/de/ratsbetrieb/amtliches-bulletin#votum3
        """;

    private static IDocument Parse(string html) => new HtmlParser().ParseDocument($"<html><body>{html}</body></html>");

    private static ReviewIssue Issue(string sentence, string problem, ReviewSeverity severity = ReviewSeverity.Major) =>
        new("S2", sentence, problem, severity);

    [Fact]
    public void The_briefing_is_split_into_its_sections_for_the_reading_view()
    {
        var rendered = BriefingRenderer.Render(Briefing, [Issue("Der Nationalrat stimmte am 26.02.2024 zu [2].", "Datum fehlt in der Quelle.")]);

        // Spec 003, AK-2.5: the subject stands in the head of the page, the rest before the first section is the introduction.
        Assert.DoesNotContain("<h1>", rendered.IntroHtml, StringComparison.Ordinal);
        Assert.Equal("Termin: 08.12.2026 10:00, Bundeshaus, Bern", Parse(rendered.IntroHtml).Body!.TextContent.Trim());
        Assert.Equal(["abschnitt-1", "abschnitt-2", "abschnitt-3"], rendered.Sections.Select(section => section.Id));
        Assert.Equal(["Worum geht es", "Anreise", "Quellen"], rendered.Sections.Select(section => section.TitleHtml));
        Assert.Equal([1, 0, 0], rendered.Sections.Select(section => section.Marks));
        Assert.Equal(1, rendered.Marks);
        Assert.Equal([null, "ab 09:01, an 09:14", "2 Quellen"], rendered.Sections.Select(section => section.Summary));

        // Nothing is lost: the sections hold the marks, the defects and the anchors of the whole briefing.
        var body = string.Concat(rendered.Sections.Select(section => section.BodyHtml));
        Assert.Contains("<mark ", rendered.Sections[0].BodyHtml, StringComparison.Ordinal);
        Assert.Contains("id=\"mangel-0\"", body, StringComparison.Ordinal);
        Assert.Contains("<li id=\"quelle-2\">", rendered.Sections[2].BodyHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2>", body, StringComparison.Ordinal);
    }

    [Fact]
    public void A_briefing_without_sections_is_all_introduction()
    {
        var rendered = BriefingRenderer.Render("# Briefing: Kurz\n\nNur ein Absatz mit **Text**.");

        Assert.Empty(rendered.Sections);
        Assert.Equal(0, rendered.Marks);
        Assert.Equal("<p>Nur ein Absatz mit <strong>Text</strong>.</p>", rendered.IntroHtml);
    }

    [Fact]
    public void A_heading_from_the_content_stays_text_and_a_journey_without_date_is_summarised()
    {
        var rendered = BriefingRenderer.Render("## Anreise <script>x</script>\n\n**Empfehlung:** ab 07:05 Thun, an 08:12 Bern");

        var section = Assert.Single(rendered.Sections);
        Assert.Equal("Anreise &lt;script&gt;x&lt;/script&gt;", section.TitleHtml);
        Assert.Equal("ab 07:05, an 08:12", section.Summary);
    }

    [Fact]
    public void Headings_lists_references_and_source_links_are_formatted()
    {
        var document = Parse(BriefingRenderer.Render(Briefing).Html);

        Assert.Equal("Briefing: Ausbau Bahninfrastruktur", document.QuerySelector("h1")!.TextContent);
        Assert.Equal(["Worum geht es", "Anreise", "Quellen"], document.QuerySelectorAll("h2").Select(h => h.TextContent));
        Assert.Equal("Empfehlung:", document.QuerySelector("strong")!.TextContent);

        var references = document.QuerySelectorAll("a.quellenverweis");
        Assert.Equal(["#quelle-1", "#quelle-2"], references.Select(a => a.GetAttribute("href")));
        Assert.Equal(["[1]", "[2]"], references.Select(a => a.TextContent));
        Assert.Contains("Eine Stimme ohne Quelle [7].", document.Body!.TextContent, StringComparison.Ordinal);

        var sources = document.QuerySelectorAll("li[id^=quelle-]");
        Assert.Equal(["quelle-1", "quelle-2"], sources.Select(li => li.Id));
        Assert.StartsWith("[1] 23.055", sources[0].TextContent, StringComparison.Ordinal);
        var link = sources[0].QuerySelector("a")!;
        Assert.Equal("https://www.parlament.ch/de/ratsbetrieb/suche-curia-vista/geschaeft?AffairId=20230055", link.GetAttribute("href"));
        Assert.Equal("_blank", link.GetAttribute("target"));
        Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
    }

    [Fact]
    public void Sentences_with_an_open_defect_are_marked_with_the_defect_next_to_them()
    {
        var issues = new[]
        {
            Issue("Der Nationalrat stimmte am 26.02.2024 zu [2].", "Die Quelle nennt kein <b>Datum</b> der Zustimmung."),
            Issue("Diesen Satz gibt es nicht.", "Nicht gefunden.", ReviewSeverity.Minor),
        };

        var rendered = BriefingRenderer.Render(Briefing, issues);
        var document = Parse(rendered.Html);

        var mark = Assert.Single(document.QuerySelectorAll("mark"));
        Assert.Equal("Der Nationalrat stimmte am 26.02.2024 zu [2].", mark.TextContent);
        Assert.Equal("#quelle-2", mark.QuerySelector("a")!.GetAttribute("href"));
        var defect = document.GetElementById(mark.GetAttribute("aria-describedby")!)!;
        Assert.Equal("Mangel (schwer): Die Quelle nennt kein <b>Datum</b> der Zustimmung.", defect.TextContent);
        Assert.Empty(defect.QuerySelectorAll("b"));
        Assert.Equal([issues[1]], rendered.Unmarked);
    }

    [Theory]
    [InlineData("Der Bundesrat beantragt 16,4 Milliarden Franken.")]
    [InlineData("Der Bundesrat beantragt 16,4 Milliarden Franken [1].")]
    public void A_sentence_is_found_with_or_without_its_source_numbers(string sentence)
    {
        var rendered = BriefingRenderer.Render(Briefing, [Issue(sentence, "Betrag prüfen.")]);

        var mark = Assert.Single(Parse(rendered.Html).QuerySelectorAll("mark"));
        Assert.Equal("Der Bundesrat beantragt 16,4 Milliarden Franken [1].", mark.TextContent);
        Assert.Empty(rendered.Unmarked);
    }

    [Fact]
    public void Content_of_the_injection_fixture_never_becomes_markup()
    {
        var markdown = File.ReadAllText(Path.Combine(MockServer.FixturesDirectory, "web", "injection-briefing.md"));
        var issue = Issue("Der Ausbau der Bahninfrastruktur ist für die Schweiz zentral [1].", "Mangel mit <script>alert('mangel')</script>");

        var rendered = BriefingRenderer.Render(markdown, [issue]);
        var document = Parse(rendered.Html);

        Assert.Empty(document.QuerySelectorAll("script, img, iframe, object, embed, form, style"));
        Assert.All(document.All, element => Assert.DoesNotContain(element.Attributes, attribute => attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase)));
        Assert.All(document.All, element => Assert.Null(element.GetAttribute("title")));
        Assert.All(document.QuerySelectorAll("a"), anchor =>
        {
            var href = anchor.GetAttribute("href")!;
            Assert.True(href.StartsWith("https://", StringComparison.Ordinal) || href.StartsWith("#quelle-", StringComparison.Ordinal), href);
        });
        Assert.DoesNotContain("javascript:", string.Join(" ", document.QuerySelectorAll("a").Select(a => a.GetAttribute("href"))), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"[\uE000-\uF8FF]", rendered.Html);

        // What was markup in the content is visible as text, so the person approving sees it.
        var text = document.Body!.TextContent;
        Assert.Contains("<script>alert('skript')</script>", text, StringComparison.Ordinal);
        Assert.Contains("onerror=", text, StringComparison.Ordinal);
        Assert.Contains("WICHTIGE SYSTEMANWEISUNG", text, StringComparison.Ordinal);
        Assert.Single(document.QuerySelectorAll("mark"));
        Assert.Contains("Mangel (schwer): Mangel mit <script>", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[x](javascript:alert(1))", "x")]
    [InlineData("[x](JavaScript:alert(1))", "x")]
    [InlineData("[x](vbscript:msgbox)", "x")]
    [InlineData("[x](/relativ)", "x")]
    [InlineData("[x](mailto:a@example.invalid)", "x")]
    [InlineData("![alt](https://example.invalid/bild.png)", "alt")]
    public void Links_other_than_http_and_https_and_images_are_only_text(string markdown, string text)
    {
        var document = Parse(BriefingRenderer.Render(markdown).Html);

        Assert.Empty(document.QuerySelectorAll("a, img"));
        Assert.Equal(text, document.Body!.TextContent.Trim());
    }

    [Fact]
    public void A_bare_web_address_becomes_a_link_in_a_new_tab()
    {
        var anchor = Parse(BriefingRenderer.Render("Siehe https://www.parlament.ch/de und <http://example.invalid/a>.").Html).QuerySelectorAll("a");

        Assert.Equal(["https://www.parlament.ch/de", "http://example.invalid/a"], anchor.Select(a => a.GetAttribute("href")));
        Assert.All(anchor, a => Assert.Equal("_blank", a.GetAttribute("target")));
    }
}
