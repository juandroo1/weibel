using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

using Weibel.Tests.Shared;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>The web UI as a whole (spec 002, task 0.3): pages, headers, health, antiforgery and the generated CSS, without cost.</summary>
public partial class WebHostTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_start_page_is_german_with_the_navigation()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        var html = await web.CreateClient().GetStringAsync("/", Token);

        Assert.Contains("<html lang=\"de\">", html, StringComparison.Ordinal);
        Assert.Contains("<title>Neues Briefing – Weibel</title>", html, StringComparison.Ordinal);
        Assert.Matches("<nav aria-label=\"Hauptnavigation\">", html);
        Assert.Matches("<a href=\"\"[^>]*aria-current=\"page\"[^>]*>Neues Briefing</a>", html);
        Assert.Matches("<a href=\"runs\"[^>]*>Briefings</a>", html);
        Assert.Contains("href=\"#inhalt\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_start_page_renders_the_form_before_it_is_interactive()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        var html = await web.CreateClient().GetStringAsync("/", Token);

        foreach (var id in new[] { "datum", "uhrzeit", "startort", "thema", "ziel", "sprache", "puffer" })
        {
            Assert.Contains($"<label for=\"{id}\"", html, StringComparison.Ordinal);
            Assert.Matches($"<(input|select) id=\"{id}\"", html);
        }

        Assert.Contains("name=\"__RequestVerificationToken\"", html, StringComparison.Ordinal);
        Assert.Contains("novalidate", html, StringComparison.Ordinal);
        // The prerendered page does not wait for the servers; the interactive page checks them.
        Assert.Contains("Prüfe Parlament-RAG und Perron …", html, StringComparison.Ordinal);
        Assert.Contains("höchstens 1.50 USD und 40 LLM-Aufrufe", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_page_of_an_unknown_run_says_it_is_not_found()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync("/runs/20261203-090000-abcd", Token);
        var html = await response.Content.ReadAsStringAsync(Token);

        // Spec 004, AK-6.2: an unknown briefing answers 404, with the words of spec 003.
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        Assert.Matches("<h1 [^>]*>Briefing nicht gefunden</h1>", html);
        Assert.Contains("<title>Briefing – Weibel</title>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_page_sends_the_security_headers_and_has_no_inline_script()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync("/", Token);
        var html = await response.Content.ReadAsStringAsync(Token);

        var policy = string.Join(", ", response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains(SecurityHeaders.ContentSecurityPolicy, policy, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", policy, StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.DoesNotMatch(InlineScript(), html);
        Assert.DoesNotContain(" on" + "click=", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Runs_without_runs_explain_what_to_do()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        var html = await web.CreateClient().GetStringAsync("/runs", Token);

        Assert.Contains("Noch keine Briefings.", html, StringComparison.Ordinal);
        Assert.Contains("Erstelle dein erstes Briefing", html, StringComparison.Ordinal);
        Assert.Matches("<a href=\"runs\"[^>]*aria-current=\"page\"", html);
    }

    [Fact]
    public async Task An_unknown_address_is_a_german_404()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync("/gibt-es-nicht", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Seite nicht gefunden", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Health_is_healthy_when_both_servers_answer()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().GetAsync("/health", Token);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.Equal(
            [("parlament", "Healthy", "Parlament-RAG erreichbar, 3 Tools"), ("perron", "Healthy", "Perron erreichbar, 3 Tools")],
            body.GetProperty("servers").EnumerateArray().Select(server =>
                (server.GetProperty("name").GetString(), server.GetProperty("status").GetString(), server.GetProperty("description").GetString())));
        Assert.Equal("Healthy", body.GetProperty("llm").GetProperty("status").GetString());
        Assert.Equal($"claude-code: claude {FakeModelReadiness.Version}", body.GetProperty("llm").GetProperty("description").GetString());
    }

    [Fact]
    public async Task Health_is_degraded_but_up_without_a_ready_model()
    {
        // Spec 003, AK-6.3: the third check, as in the container without the Claude Code CLI.
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture) { Model = FakeModelReadiness.MissingInContainer() };

        using var response = await web.CreateClient().GetAsync("/health", Token);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Degraded", body.GetProperty("status").GetString());
        Assert.All(body.GetProperty("servers").EnumerateArray(), server => Assert.Equal("Healthy", server.GetProperty("status").GetString()));
        Assert.Equal(2, body.GetProperty("servers").GetArrayLength());
        Assert.Equal("Degraded", body.GetProperty("llm").GetProperty("status").GetString());
        Assert.Equal("claude-code: 'claude' nicht gefunden (im Container).", body.GetProperty("llm").GetProperty("description").GetString());
    }

    [Fact]
    public async Task Health_is_degraded_but_up_without_one_server()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture, ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString()));

        using var response = await web.CreateClient().GetAsync("/health", Token);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Degraded", body.GetProperty("status").GetString());
        var perron = body.GetProperty("servers").EnumerateArray().Single(server => server.GetProperty("name").GetString() == "perron");
        Assert.Equal("Degraded", perron.GetProperty("status").GetString());
        Assert.StartsWith("Perron", perron.GetProperty("description").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_form_post_without_antiforgery_token_is_rejected()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await web.CreateClient().PostAsync("/", new FormUrlEncodedContent([KeyValuePair.Create("_handler", "neu")]), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_generated_css_holds_the_classes_of_the_components()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);
        var client = web.CreateClient();

        var html = await client.GetStringAsync("/", Token);
        var href = StyleSheet().Match(html).Groups[1].Value;
        var css = await client.GetStringAsync(href, Token);

        Assert.StartsWith("css/app.", href, StringComparison.Ordinal);
        // .bg-mark and .bg-warn-soft come also from the briefing renderer (Briefing/), .prose from the typography plugin;
        // .knopf-haupt and .karte from @layer components, the colours from @theme (design foundation of spec 003).
        foreach (var name in (string[])[".bg-accent-soft", ".text-accent-strong", ".bg-warn-soft", ".knopf-haupt", ".knopf-gefahr", ".karte", ".abzeichen", ".sr-only", ".max-w-6xl", ".prose", ".bg-mark", ".text-ink", ".bg-ok-soft", ".lg\\:sticky", ".group-open\\:rotate-180", ".wrap-break-word", ".border-l-warn", ".lg\\:block"])
        {
            Assert.Contains(name, css, StringComparison.Ordinal);
        }

        var compact = css.Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains("--color-accent:#2050c8", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("--color-accent-700", compact, StringComparison.Ordinal);
        Assert.Contains("@font-face{font-family:Inter;", compact, StringComparison.Ordinal);
        Assert.Contains("--font-sans:\"Inter\"", compact, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_font_is_served_by_the_app_itself()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);
        var client = web.CreateClient();

        var html = await client.GetStringAsync("/", Token);
        var css = await client.GetStringAsync(StyleSheet().Match(html).Groups[1].Value, Token);
        using var font = await client.GetAsync("fonts/InterVariable.woff2", Token);

        // The style sheet points at the font relative to css/, so it stays on this server (font-src 'self', AK-2.3).
        Assert.Contains("url(../fonts/InterVariable.woff2)", css.Replace("\"", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(System.Net.HttpStatusCode.OK, font.StatusCode);
        Assert.Equal("font/woff2", font.Content.Headers.ContentType?.MediaType);
        Assert.True((await font.Content.ReadAsByteArrayAsync(Token)).AsSpan().StartsWith("wOF2"u8));
        Assert.DoesNotMatch(@"url\(\s*[""']?https?:", css);
    }

    [Fact]
    public async Task An_invalid_configuration_stops_the_start()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture, ("WEIBEL_WEB_MAX_ACTIVE_RUNS", "0"));

        Assert.ThrowsAny<Exception>(() => web.CreateClient());
    }

    [Theory]
    [InlineData("/", true)]
    [InlineData("/runs", true)]
    [InlineData("/runs/20261203-090000-abcd/files/briefing.md", true)]
    [InlineData("/health", false)]
    [InlineData("/_blazor/negotiate", false)]
    [InlineData("/_framework/blazor.web.js", false)]
    [InlineData("/css/app.css", false)]
    public void Only_pages_and_downloads_are_traced(string path, bool traced) => Assert.Equal(traced, WebApp.IsTraced(path));

    [GeneratedRegex("<script(?![^>]*\\bsrc=)[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex InlineScript();

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"(css/app[^\"]*)\"")]
    private static partial Regex StyleSheet();
}
