using System.Text.RegularExpressions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Tests;

using static Microsoft.Playwright.Assertions;

namespace Weibel.Browser.Tests;

/// <summary>
/// The pages of the accounts in a real browser (spec 004, task 2.2, AK-9.2): setup, account with key, model and
/// two-factor, administration, sign-in with a one-time password and «Passwort festlegen», sign-in with a code. On every
/// page axe, no scrolling sideways and, at 1280 pixels, the keyboard reaches everything. Fakes only: no cost (AK-9.3).
/// </summary>
public sealed partial class AccountWalkTests
{
    private const string Sandro = "sandro@example.ch";
    private const string Andrea = "andrea@example.ch";
    private const string Password = "ein langes Passwort 42";

    static AccountWalkTests() => SetDefaultExpectTimeout(20_000);

    public static TheoryData<int, int, bool> Screens => new() { { 1280, 900, true }, { 360, 800, false } };

    [GeneratedRegex(@"[A-Z0-9]{4}(-[A-Z0-9]{4}){3,}")]
    private static partial Regex OneTimePasswordFormat();

    [Theory]
    [MemberData(nameof(Screens))]
    public async Task An_administrator_sets_up_weibel_and_a_second_person_signs_in(int width, int height, bool keyboard)
    {
        await using var fixture = new RunFixture();
        await using var server = new WebUiServer(fixture, new WebUiOptions(Accounts: true));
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
        });
        var page = await context.NewPageAsync();
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        var screen = $"{width} Pixel";

        async Task Check(string state, bool keys = true)
        {
            await PageChecks.CheckAsync(page, $"{state}, {screen}");
            if (keyboard && keys)
            {
                await PageChecks.KeyboardReachesEverythingAsync(page, state);
            }
        }

        async Task Interactive() => await Expect(page.Locator("main[data-interaktiv=ja]")).ToHaveCountAsync(1);

        // 1. Ersteinrichtung: every page leads there while there is no account.
        await page.GotoAsync("");
        await Expect(page).ToHaveURLAsync(new Regex("/einrichtung$"));
        await Expect(page).ToHaveTitleAsync("Ersteinrichtung – Weibel");
        await Check("Ersteinrichtung");
        await page.GetByLabel("E-Mail-Adresse").FillAsync(Sandro);
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync(Password);
        await page.GetByLabel("Passwort wiederholen").FillAsync(Password);
        await page.GetByLabel("Einrichtungscode").FillAsync(server.Services.GetRequiredService<SetupCode>().Current!);
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();

        // 2. Signed in: the header names the person, with administration, account and sign-out.
        await Expect(page).ToHaveTitleAsync("Neues Briefing – Weibel");
        var header = page.Locator("header");
        await Expect(header).ToContainTextAsync(Sandro);
        await Expect(header.GetByRole(AriaRole.Link, new() { Name = "Verwaltung" })).ToBeVisibleAsync();
        await Expect(header.GetByRole(AriaRole.Button, new() { Name = "Abmelden" })).ToBeVisibleAsync();
        await Check("Neues Briefing ohne Schlüssel", keys: false);

        // 3. Konto: key (checked by the fake Anthropic), model and cost limit.
        await page.GotoAsync("konto");
        await Interactive();
        await Check("Konto ohne Schlüssel");
        await Expect(page.Locator("main .knopf-haupt")).ToHaveCountAsync(1);
        await page.Locator("input#schluessel").FillAsync(FakeAnthropic.ValidKey);
        await page.GetByRole(AriaRole.Button, new() { Name = "Prüfen und speichern" }).ClickAsync();
        await Expect(page.GetByTestId("schluessel-maskiert")).ToContainTextAsync("sk-ant-");
        await page.GetByRole(AriaRole.Radio, new() { NameRegex = new Regex("^Haiku 5\\.5") }).CheckAsync();
        await page.GetByTestId("modell-karte").GetByRole(AriaRole.Button, new() { Name = "Speichern" }).ClickAsync();
        await Expect(page.GetByTestId("modell-meldung")).ToBeVisibleAsync();
        await Check("Konto mit Schlüssel");
        await Expect(page.Locator("main .knopf-haupt")).ToHaveCountAsync(1);
        var widths = await page.Locator("main section, main [data-testid=api-schluessel]").EvaluateAllAsync<double[]>("cards => cards.map(card => card.getBoundingClientRect().width)");
        Assert.Single(widths.Distinct());

        // 4. Zwei-Faktor: QR code and key, a code of the app, the recovery codes once.
        await page.GotoAsync("konto/zwei-faktor");
        await Check("Zwei-Faktor aus");
        await page.GetByRole(AriaRole.Button, new() { Name = "Einrichten" }).ClickAsync();
        await Expect(page.GetByTestId("qr-code")).ToBeVisibleAsync();
        Assert.False(string.IsNullOrWhiteSpace(await page.GetByRole(AriaRole.Img).First.GetAttributeAsync("alt")));
        await Check("Zwei-Faktor einrichten");
        var key = (await page.GetByTestId("schluessel").TextContentAsync())!.Replace(" ", string.Empty, StringComparison.Ordinal).Trim().ToUpperInvariant();
        await page.GetByLabel("Code aus der App").FillAsync(Totp.Code(key));
        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen und einschalten" }).ClickAsync();
        await Expect(page.GetByTestId("wiederherstellungscodes")).ToBeVisibleAsync();
        await Check("Zwei-Faktor eingeschaltet, Wiederherstellungscodes");

        // 5. Verwaltung: a new account with its one-time password, then the question before deleting another one.
        await page.GotoAsync("verwaltung");
        await Interactive();
        await Check("Verwaltung");
        await page.GetByLabel("E-Mail-Adresse").FillAsync(Andrea);
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();
        var oneTime = page.GetByTestId("einmal-passwort");
        await Expect(oneTime).ToBeVisibleAsync();
        var andreasPassword = OneTimePasswordFormat().Match((await oneTime.TextContentAsync())!).Value;
        Assert.NotEmpty(andreasPassword);
        await Check("Verwaltung, neues Konto");
        await page.GetByLabel("E-Mail-Adresse").FillAsync("beat@example.ch");
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();
        var beat = page.Locator("li[data-account]", new() { HasText = "beat@example.ch" });
        await Expect(beat).ToBeVisibleAsync();
        await beat.GetByRole(AriaRole.Button, new() { Name = "Löschen" }).ClickAsync();
        var question = page.GetByRole(AriaRole.Alertdialog);
        await Expect(question).ToBeFocusedAsync();
        await Check("Verwaltung, Rückfrage vor dem Löschen", keys: false);
        await question.GetByRole(AriaRole.Button, new() { Name = "Ja, löschen" }).ClickAsync();
        await Expect(beat).ToHaveCountAsync(0);

        // 6. Andrea signs in with the one-time password and sets her own.
        await header.GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).ClickAsync();
        await Expect(page).ToHaveTitleAsync("Anmelden – Weibel");
        await Check("Anmelden");
        await page.GetByLabel("E-Mail-Adresse").FillAsync(Andrea);
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync("ein falsches Passwort");
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page.GetByTestId("anmeldung-fehler")).ToBeVisibleAsync();
        await Check("Anmelden mit Fehler");
        await page.GetByLabel("E-Mail-Adresse").FillAsync(Andrea);
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync(andreasPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/konto/passwort$"));
        await Check("Passwort festlegen");
        await page.GetByLabel("Neues Passwort", new() { Exact = true }).FillAsync(Password);
        await page.GetByLabel("Neues Passwort wiederholen").FillAsync(Password);
        await page.GetByRole(AriaRole.Button).Filter(new() { HasText = "Passwort" }).Last.ClickAsync();
        await Expect(page).ToHaveTitleAsync("Neues Briefing – Weibel");
        await Expect(page.Locator("header")).ToContainTextAsync(Andrea);
        await Expect(page.Locator("header").GetByRole(AriaRole.Link, new() { Name = "Verwaltung" })).ToHaveCountAsync(0);

        // 7. Sandro signs in with a code of the app.
        await page.Locator("header").GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).ClickAsync();
        await page.GetByLabel("E-Mail-Adresse").FillAsync(Sandro);
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync(Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/konto/anmelden/code"));
        await Check("Code eingeben");
        await page.GetByLabel("Code aus der App").FillAsync(Totp.Code(key));
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page.Locator("header")).ToContainTextAsync(Sandro);

        Assert.Empty(errors);
    }
}
