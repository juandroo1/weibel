using System.Text.RegularExpressions;

using Microsoft.Playwright;

using Weibel.Tests.Shared;

using static Microsoft.Playwright.Assertions;

namespace Weibel.Browser.Tests;

/// <summary>
/// The walk of the persona in a real browser (spec 002, task 2.1, AK-7.1 to AK-7.3): form, progress, rejection with a
/// comment, approval despite a defect, calendar file, list of runs. At 1280 pixels with the keyboard only, at 360
/// pixels by touch. On every page axe and no scrolling sideways. Fake models and the mocks: no cost.
/// </summary>
public sealed partial class PersonaTests
{
    static PersonaTests() => SetDefaultExpectTimeout(20_000);

    public static TheoryData<int, int, bool> Screens => new() { { 1280, 900, true }, { 360, 800, false } };

    [Theory]
    [MemberData(nameof(Screens))]
    public async Task Andrea_prepares_an_appointment_from_the_form_to_the_calendar_file(int width, int height, bool keyboard)
    {
        await using var fixture = new RunFixture();
        await using var server = new WebUiServer(fixture);
        var (playwright, browser) = await Browsers.LaunchAsync();
        using var _ = playwright;
        await using var __ = browser;
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = server.BaseAddress.ToString(),
            ViewportSize = new ViewportSize { Width = width, Height = height },
            IsMobile = !keyboard,
            HasTouch = !keyboard,
            Locale = "de-CH",
            AcceptDownloads = true,
        });
        var page = await context.NewPageAsync();
        var errors = new List<string>();
        page.Console += (_, message) => { if (message.Type == "error") errors.Add(message.Text); };
        page.PageError += (_, error) => errors.Add(error);
        var screen = $"{width} Pixel";

        try
        {
            // Activate a control as the persona does: with the keyboard (focus, Enter) or by touch.
            async Task Press(ILocator control)
            {
                if (keyboard)
                {
                    await control.FocusAsync();
                    await page.Keyboard.PressAsync("Enter");
                }
                else
                {
                    await control.TapAsync();
                }
            }

            // 1. Neues Briefing: the page is interactive once it shows the state of both servers.
            await page.GotoAsync("");
            await Expect(page.Locator("[data-server]")).ToHaveCountAsync(2);
            await Expect(page).ToHaveTitleAsync("Neues Briefing – Weibel");
            Assert.Equal("de", await page.Locator("html").GetAttributeAsync("lang"));
            if (keyboard)
            {
                // After loading, Blazor puts the focus on the heading; from the top of the page the skip link comes first.
                await Expect(page.Locator("h1")).ToBeFocusedAsync();

                // Usability task 2.2, B6: the focused heading has no frame; it looked like a selected field.
                Assert.Equal("none", await page.Locator("h1").EvaluateAsync<string>("e => getComputedStyle(e).outlineStyle"));
                await PageChecks.TabFromTopAsync(page);
                Assert.Equal("Zum Inhalt", await page.EvaluateAsync<string>("() => document.activeElement.textContent.trim()"));
                await PageChecks.KeyboardReachesEverythingAsync(page, "Neues Briefing");
            }

            await PageChecks.CheckAsync(page, $"Neues Briefing, leer, {screen}");

            // Without a place of departure and a topic: the messages stand at the fields, the focus goes to the first.
            await page.Locator("#datum").FillAsync("2026-12-08");
            await page.Locator("#uhrzeit").FillAsync("10:00");
            await Press(page.GetByRole(AriaRole.Button, new() { Name = "Briefing erstellen" }));
            await Expect(page.Locator("#startort")).ToHaveAttributeAsync("aria-invalid", "true");
            await Expect(page.Locator("#startort")).ToBeFocusedAsync();
            await PageChecks.CheckAsync(page, $"Neues Briefing, mit Fehlern, {screen}");

            await page.Locator("#startort").FillAsync("Muri bei Bern");
            await page.Locator("#thema").FillAsync("Ausbau Bahninfrastruktur");
            await Press(page.GetByRole(AriaRole.Button, new() { Name = "Briefing erstellen" }));

            // 2. Briefing: progress until it waits for the decision; the live region says so.
            await Expect(page).ToHaveURLAsync(RunPage());
            var runUrl = page.Url;
            await Expect(page.GetByTestId("status")).ToHaveTextAsync("wartet auf dich");
            await Expect(page.Locator("p[role=status]")).ToHaveTextAsync("Status: wartet auf dich");
            await Expect(page.Locator("#entscheid")).ToHaveTextAsync("Bitte lies das Briefing und entscheide.");
            await Expect(page.Locator("article mark")).ToBeVisibleAsync();
            await Expect(page.GetByTestId("ablehnungen")).ToHaveTextAsync(new Regex("^Abgelehnt: 0 von 3 Mal\\."));
            await PageChecks.CheckAsync(page, $"Briefing wartet, {screen}");
            var sections = page.Locator("article details[data-abschnitt]");
            var all = page.Locator("[data-alle-abschnitte]");

            // Spec 003, AK-2.5: «Alle aufklappen» opens every section, and a reference opens the closed sources.
            await Press(all);
            await Expect(all).ToHaveTextAsync("Alle zuklappen");
            Assert.All(await sections.EvaluateAllAsync<bool[]>("list => list.map(e => e.open)"), Assert.True);
            await PageChecks.CheckAsync(page, $"Briefing aufgeklappt, {screen}");
            await Press(all);
            await Expect(all).ToHaveTextAsync("Alle aufklappen");
            Assert.All(await sections.EvaluateAllAsync<bool[]>("list => list.map(e => e.open)"), Assert.False);
            await Press(all);
            var sources = page.Locator("article details:has(li[id^=quelle-])");
            await Press(sources.Locator("summary"));
            await Expect(sources).ToHaveJSPropertyAsync("open", false);
            await Press(page.Locator("article details[open] a.quellenverweis").First);
            await Expect(sources).ToHaveJSPropertyAsync("open", true);
            await Expect(sources.Locator("li[id^=quelle-]").First).ToBeFocusedAsync();
            await Expect(page).ToHaveURLAsync(runUrl);

            ILocator approve;
            if (!keyboard)
            {
                // AK-4.3: on phones the bar with the actions stays at the bottom of the screen while the briefing is read.
                var bar = page.GetByTestId("aktionsleiste");
                await page.Locator("article").EvaluateAsync("e => e.scrollIntoView({ block: 'start' })");
                var edges = await bar.EvaluateAsync<double[]>("e => [e.getBoundingClientRect().top, e.getBoundingClientRect().bottom]");
                var article = await page.Locator("article").EvaluateAsync<double>("e => e.getBoundingClientRect().bottom");
                Assert.True(edges[1] <= height + 0.5 && edges[1] >= height - 0.5, $"Aktionsleiste endet bei {edges[1]} Pixel, Fenster {height} Pixel hoch.");
                Assert.True(article > edges[0], "Die Aktionsleiste liegt nicht über dem Briefing.");
                approve = bar.GetByRole(AriaRole.Button, new() { Name = "Freigeben", Exact = true });
                var box = (await approve.BoundingBoxAsync())!;
                Assert.True(box.Y >= 0 && box.Y + box.Height <= height, $"Freigeben bei {box.Y} bis {box.Y + box.Height} Pixel.");
            }
            else
            {
                // AK-4.3: from 1024 pixels the decision stands beside the briefing and stays while scrolling.
                await Expect(page.GetByTestId("aktionsleiste")).ToBeHiddenAsync();
                approve = page.GetByRole(AriaRole.Complementary, new() { Name = "Prüfung und Entscheidung" }).GetByRole(AriaRole.Button, new() { Name = "Freigeben", Exact = true });
                await page.Locator("footer").ScrollIntoViewIfNeededAsync();
                var box = (await approve.BoundingBoxAsync())!;
                Assert.True(box.Y >= 0 && box.Y + box.Height <= height, $"Freigeben nach dem Scrollen bei {box.Y} bis {box.Y + box.Height} Pixel.");
                await PageChecks.KeyboardReachesEverythingAsync(page, "Briefing wartet");
            }

            // 3. Reject: the comment is required; then the author revises and the run waits again.
            await Press(page.GetByRole(AriaRole.Button, new() { Name = "Ablehnen mit Kommentar" }));
            await Expect(page.Locator("#kommentar")).ToBeFocusedAsync();
            await Press(page.GetByRole(AriaRole.Button, new() { Name = "Ablehnung senden" }));
            await Expect(page.Locator("#kommentar-fehler")).ToHaveTextAsync("Bitte schreibe einen Kommentar: Was soll Weibel ändern?");
            await Expect(page.Locator("#kommentar")).ToHaveAttributeAsync("aria-invalid", "true");
            await PageChecks.CheckAsync(page, $"Ablehnung ohne Kommentar, {screen}");
            await page.Locator("#kommentar").FillAsync("Bitte das Datum der Zustimmung belegen.");
            await Press(page.GetByRole(AriaRole.Button, new() { Name = "Ablehnung senden" }));
            await Expect(page.GetByTestId("ablehnungen")).ToHaveTextAsync(new Regex("^Abgelehnt: 1 von 3 Mal\\."));
            await Expect(page.GetByTestId("letzter-kommentar")).ToContainTextAsync("Bitte das Datum der Zustimmung belegen.");
            await Expect(page.GetByTestId("status")).ToHaveTextAsync("wartet auf dich");

            // 4. Approve despite the open defect: the page asks first, with the focus on the question.
            await Press(approve);
            var question = page.GetByRole(AriaRole.Alertdialog);
            await Expect(question).ToBeFocusedAsync();
            await Expect(question.Locator("#freigeben-frage")).ToHaveTextAsync("Trotz 1 offenen Mangels freigeben?");
            // The whole question in the window, also on a phone (task 2.1, finding 4).
            await Expect(question).ToBeInViewportAsync(new() { Ratio = 1 });
            await PageChecks.CheckAsync(page, $"Rückfrage vor der Freigabe, {screen}");
            await Press(page.GetByRole(AriaRole.Button, new() { Name = "Ja, freigeben" }));
            await Expect(page.GetByTestId("ergebnis")).ToHaveTextAsync("Freigegeben: Briefing und Kalenderdatei sind bereit.");
            await Expect(page.GetByTestId("downloads").Locator("a.knopf-haupt")).ToHaveCountAsync(2);
            await Expect(page.GetByTestId("ablehnungen")).ToHaveTextAsync("1");
            await Expect(page.Locator("p[role=status]")).ToHaveTextAsync("Status: freigegeben");
            await PageChecks.CheckAsync(page, $"Ergebnis, {screen}");
            if (keyboard)
            {
                await PageChecks.KeyboardReachesEverythingAsync(page, "Ergebnis");
            }

            // 5. The calendar file: a download, the page stays.
            var download = await page.RunAndWaitForDownloadAsync(() => Press(page.Locator("a[download='anreise.ics']")));
            Assert.Equal("anreise.ics", download.SuggestedFilename);
            using (var reader = new StreamReader((await download.CreateReadStreamAsync())!))
            {
                Assert.StartsWith("BEGIN:VCALENDAR", await reader.ReadToEndAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
            }

            Assert.Equal(runUrl, page.Url);

            // 6. Briefings: the briefing is there; the filter works and is kept in the address.
            await Press(page.GetByRole(AriaRole.Navigation, new() { Name = "Hauptnavigation" }).GetByRole(AriaRole.Link, new() { Name = "Briefings" }));
            await Expect(page).ToHaveURLAsync(new Regex("/runs$"));
            await Expect(page.Locator("[data-run]:visible")).ToHaveCountAsync(1);
            await Expect(page.Locator("[data-run]:visible [data-testid=status]")).ToHaveTextAsync("freigegeben");
            await PageChecks.CheckAsync(page, $"Briefings, {screen}");
            await Press(page.GetByRole(AriaRole.Navigation, new() { Name = "Filter" }).GetByRole(AriaRole.Link, new() { Name = "Wartet auf dich · 0" }));
            await Expect(page).ToHaveURLAsync(new Regex("status=wartet$"));
            await Expect(page.GetByTestId("leer")).ToContainTextAsync("Keine Briefings mit Status «wartet auf dich».");
            await Expect(page.Locator("[data-testid=filter] a[aria-current=page]")).ToHaveTextAsync("Wartet auf dich · 0");
            await PageChecks.CheckAsync(page, $"Briefings, leerer Filter, {screen}");
            if (keyboard)
            {
                await PageChecks.KeyboardReachesEverythingAsync(page, "Briefings");
            }

            Assert.Empty(errors);
        }
        catch (Exception exception) when (exception is not Xunit.Sdk.SkipException)
        {
            // Where the walk stood: address and picture of the page, also for the CI log.
            var picture = Path.Combine(Path.GetTempPath(), $"weibel-browser-{width}-{DateTime.UtcNow:HHmmssfff}.png");
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = picture, FullPage = true });
            throw new Xunit.Sdk.XunitException(
                $"{exception.Message}{Environment.NewLine}Seite: {page.Url}, Bild: {picture}, Konsole: {string.Join(" | ", errors)}",
                exception);
        }
    }

    [Fact]
    public async Task The_runs_without_runs_explain_what_to_do()
    {
        await using var fixture = new RunFixture();
        await using var server = new WebUiServer(fixture);
        var (playwright, browser) = await Browsers.LaunchAsync();
        using var _ = playwright;
        await using var __ = browser;
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { BaseURL = server.BaseAddress.ToString() });

        await page.GotoAsync("runs");

        await Expect(page.GetByTestId("keine")).ToContainTextAsync("Noch keine Briefings.");
        await PageChecks.CheckAsync(page, "Briefings ohne Einträge");
    }

    [GeneratedRegex(@"/runs/\d{8}-\d{6}-[0-9a-f]{4}$")]
    private static partial Regex RunPage();
}
