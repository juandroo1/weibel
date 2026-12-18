using System.Text.RegularExpressions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Tests;
using Weibel.Workflow.Runs;

using static Microsoft.Playwright.Assertions;

namespace Weibel.Browser.Tests;

/// <summary>
/// Screenshots of all pages and states for the acceptance of the design (spec 003, task 2.1): only with
/// <c>WEIBEL_SCREENS=1</c>, into <c>TestResults/screens/</c> of the repository (not checked in). Fake models and mocks,
/// no cost. Every state is also checked with axe and for sideways scrolling (AK-7.1).
/// </summary>
public sealed partial class ScreenshotTests
{
    static ScreenshotTests() => SetDefaultExpectTimeout(20_000);

    public static TheoryData<int, int> Widths => new() { { 1280, 900 }, { 360, 800 } };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [MemberData(nameof(Widths))]
    public async Task The_form_in_all_its_states(int width, int height)
    {
        var shots = Shots.Start(width);

        await using (var session = await Session.StartAsync(width, height))
        {
            var page = session.Page;
            await page.GotoAsync("");
            await Expect(page.Locator("[data-server]")).ToHaveCountAsync(2);
            await shots.TakeAsync(page, "10-formular-leer");

            await page.GetByRole(AriaRole.Button, new() { Name = "Briefing erstellen" }).ClickAsync();
            await Expect(page.Locator("#startort")).ToHaveAttributeAsync("aria-invalid", "true");
            await shots.TakeAsync(page, "11-formular-fehler");

            await page.ReloadAsync();
            await Expect(page.Locator("[data-server]")).ToHaveCountAsync(2);
            await page.Locator("#datum").FillAsync("2026-12-08");
            await page.Locator("#uhrzeit").FillAsync("10:00");
            await page.Locator("#startort").FillAsync("Muri bei Bern");
            await page.Locator("#thema").PressSequentiallyAsync("26.025");
            await Expect(page.Locator("#thema-erkannt")).ToContainTextAsync("Geschäftsnummer");
            await shots.TakeAsync(page, "12-formular-geschaeftsnummer");

            await page.Locator("#thema").FillAsync("");
            await page.Locator("#thema").PressSequentiallyAsync("24.12");
            await page.Locator("#thema").BlurAsync();
            await Expect(page.Locator("#thema")).ToHaveAttributeAsync("aria-invalid", "true");
            await shots.TakeAsync(page, "13-formular-nummernformat");

            await page.Locator("#thema").FillAsync("Ausbau Bahninfrastruktur");
            await page.Locator("[data-testid=technisch] summary").ClickAsync();
            await shots.TakeAsync(page, "14-formular-technische-angaben");
        }

        await using (var session = await Session.StartAsync(width, height, new WebUiOptions(ModelReady: false)))
        {
            await session.Page.GotoAsync("");
            await Expect(session.Page.Locator("[data-server]")).ToHaveCountAsync(2);
            await Expect(session.Page.GetByRole(AriaRole.Button, new() { Name = "Briefing erstellen" })).ToBeDisabledAsync();
            await shots.TakeAsync(session.Page, "15-formular-ohne-sprachmodell");
        }

        await using (var session = await Session.StartAsync(width, height, new WebUiOptions(ParlamentDown: true)))
        {
            await session.Page.GotoAsync("");
            await Expect(session.Page.Locator("[data-server]")).ToHaveCountAsync(2);
            await Expect(session.Page.Locator("[data-server]").First).Not.ToContainTextAsync("bereit");
            await shots.TakeAsync(session.Page, "16-formular-ohne-parlamentsdaten");
        }
    }

    [Theory]
    [MemberData(nameof(Widths))]
    public async Task A_briefing_in_progress_and_its_ends(int width, int height)
    {
        var shots = Shots.Start(width);

        await using (var session = await Session.StartAsync(width, height, new WebUiOptions(AuthorHangs: true)))
        {
            var page = session.Page;
            await StartAsync(page);
            // Research and journey run at the same time first; wait for the author alone.
            await Expect(page.Locator("[data-step-state=active]", new() { HasText = "Briefing schreiben" })).ToBeVisibleAsync();
            await Expect(page.Locator("[data-step-state=active]")).ToHaveCountAsync(1);
            await shots.TakeAsync(page, "20-in-arbeit");

            await page.GetByRole(AriaRole.Button, new() { Name = "Abbrechen" }).ClickAsync();
            await Expect(page.Locator("#abbrechen-frage")).ToBeVisibleAsync();
            await shots.TakeAsync(page, "21-in-arbeit-rueckfrage");

            await page.GetByRole(AriaRole.Button, new() { Name = "Ja, abbrechen" }).ClickAsync();
            await Expect(page.GetByTestId("meldung")).ToBeVisibleAsync();
            await shots.TakeAsync(page, "22-abgebrochen");
        }

        await using (var session = await Session.StartAsync(width, height))
        {
            var page = session.Page;
            var failed = await SaveAsync(session.Fixture, RunStatus.Failed, "Entlastungspaket 2027", 1,
                "Claude Code CLI ('claude') nicht gefunden. Das Abo-Backend läuft nur lokal; sonst WEIBEL_LLM_BACKEND=api mit API-Key.");
            var budget = await SaveAsync(session.Fixture, RunStatus.BudgetExceeded, "Ausbau Bahninfrastruktur", 2, "Budget erreicht: 1.52 von 1.50 USD.");
            var interrupted = await SaveAsync(session.Fixture, RunStatus.Running, "Individualbesteuerung", 3, null);
            var rejected = await SaveAsync(session.Fixture, RunStatus.Rejected, "13. AHV-Rente", 4, "Abgelehnt.", rejections: 3);

            await page.GotoAsync($"runs/{failed}");
            await Expect(page.GetByTestId("meldung")).ToBeVisibleAsync();
            await shots.TakeAsync(page, "23-fehler");
            await page.Locator("[data-testid=technisch] summary").ClickAsync();
            await Expect(page.GetByTestId("technische-meldung")).ToBeVisibleAsync();
            await shots.TakeAsync(page, "24-fehler-technische-angaben");

            foreach (var (runId, name) in new[] { (budget, "25-kostenlimit"), (interrupted, "26-unterbrochen"), (rejected, "27-abgelehnt") })
            {
                await page.GotoAsync($"runs/{runId}");
                await Expect(page.GetByTestId("meldung")).ToBeVisibleAsync();
                await shots.TakeAsync(page, name);
            }

            await page.GotoAsync("runs/20261203-090000-abcd");
            await Expect(page.Locator("h1")).ToHaveTextAsync("Briefing nicht gefunden");
            await shots.TakeAsync(page, "28-nicht-gefunden");
        }
    }

    [Theory]
    [MemberData(nameof(Widths))]
    public async Task The_approval_and_the_result(int width, int height)
    {
        var shots = Shots.Start(width);
        await using var session = await Session.StartAsync(width, height);
        var page = session.Page;
        var decision = page.Locator("section[aria-labelledby=aktionen]");

        var runId = await StartAsync(page);
        await Expect(page.Locator("#entscheid")).ToHaveTextAsync("Bitte lies das Briefing und entscheide.");
        await shots.TakeAsync(page, "30-freigabe", window: true);

        await page.GetByRole(AriaRole.Button, new() { Name = "Alle aufklappen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Alle zuklappen" })).ToBeVisibleAsync();
        await shots.TakeAsync(page, "31-freigabe-aufgeklappt");

        using (var terminal = session.Fixture.Store.TryLock(runId))
        {
            Assert.NotNull(terminal);
            await page.ReloadAsync();
            await Expect(page.GetByTestId("gesperrt")).ToBeVisibleAsync();
            await shots.TakeAsync(page, "32-freigabe-im-terminal");
        }

        await page.ReloadAsync();
        await decision.GetByRole(AriaRole.Button, new() { Name = "Freigeben" }).ClickAsync();
        await Expect(page.Locator("#freigeben-frage")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "33-freigabe-rueckfrage", window: true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Zurück" }).ClickAsync();

        await decision.GetByRole(AriaRole.Button, new() { Name = "Ablehnen mit Kommentar" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Ablehnung senden" }).ClickAsync();
        await Expect(page.Locator("#kommentar")).ToHaveAttributeAsync("aria-invalid", "true");
        await shots.TakeAsync(page, "34-ablehnen-ohne-kommentar", window: true);

        await page.Locator("#kommentar").FillAsync("Bitte das Datum der Zustimmung belegen.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Ablehnung senden" }).ClickAsync();
        await Expect(page.GetByTestId("letzter-kommentar")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("ablehnungen")).ToHaveTextAsync(new Regex("^Abgelehnt: 1 von 3 Mal\\."));
        await shots.TakeAsync(page, "35-nach-ablehnung", window: true);

        await decision.GetByRole(AriaRole.Button, new() { Name = "Freigeben" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Ja, freigeben" }).ClickAsync();
        await Expect(page.GetByTestId("ergebnis")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "36-ergebnis", window: true);

        await page.Locator("[data-testid=technisch] summary").ClickAsync();
        await Expect(page.GetByTestId("lauf-id")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "37-ergebnis-technische-angaben");
    }

    [Theory]
    [MemberData(nameof(Widths))]
    public async Task The_overview(int width, int height)
    {
        var shots = Shots.Start(width);
        await using var session = await Session.StartAsync(width, height);
        var page = session.Page;

        await page.GotoAsync("runs");
        await Expect(page.GetByTestId("keine")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "40-briefings-keine");

        await SaveAsync(session.Fixture, RunStatus.AwaitingApproval, "Armeebotschaft 2026", 5, null);
        await SaveAsync(session.Fixture, RunStatus.Approved, "13. AHV-Rente", 60 * 14, null);
        await SaveAsync(session.Fixture, RunStatus.Failed, "Entlastungspaket 2027", 60 * 15, "Claude Code CLI ('claude') nicht gefunden.");
        await SaveAsync(session.Fixture, RunStatus.Cancelled, "Individualbesteuerung", 60 * 72, "Abgebrochen.");
        await SaveAsync(session.Fixture, RunStatus.BudgetExceeded, "Ausbau Bahninfrastruktur", 60 * 80, "Budget erreicht.");
        await SaveAsync(session.Fixture, RunStatus.Running, "Verkehrsfinanzierung", 60 * 96, null);

        await page.GotoAsync("runs");
        await Expect(page.GetByTestId("anzahl")).ToHaveTextAsync("6 Briefings");
        await shots.TakeAsync(page, "41-briefings");

        await page.GotoAsync("runs?status=nicht-abgeschlossen");
        await Expect(page.GetByTestId("anzahl")).ToHaveTextAsync("4 von 6 Briefings");
        await shots.TakeAsync(page, "42-briefings-nicht-abgeschlossen");

        await page.GotoAsync("runs?status=laeuft");
        await Expect(page.GetByTestId("leer")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "43-briefings-filter-leer");

        await page.GotoAsync("");
        await Expect(page.Locator("[data-server]")).ToHaveCountAsync(2);
        await page.Locator("footer").ScrollIntoViewIfNeededAsync();
        await shots.TakeAsync(page, "44-formular-letzte-briefings");
    }

    /// <summary>The pages of the accounts (spec 004, task 2.2): setup, sign-in, code, password, account, two-factor, administration.</summary>
    [Theory]
    [MemberData(nameof(Widths))]
    public async Task The_account_pages(int width, int height)
    {
        const string password = "ein langes Passwort 42";
        var shots = Shots.Start(width);
        await using var session = await Session.StartAsync(width, height, new WebUiOptions(Accounts: true));
        var page = session.Page;
        async Task Interactive() => await Expect(page.Locator("main[data-interaktiv=ja]")).ToHaveCountAsync(1);

        await page.GotoAsync("");
        await Expect(page).ToHaveTitleAsync("Ersteinrichtung – Weibel");
        await shots.TakeAsync(page, "50-einrichtung");
        await page.GetByLabel("E-Mail-Adresse").FillAsync("sandro@example.ch");
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync(password);
        await page.GetByLabel("Passwort wiederholen").FillAsync(password);
        await page.GetByLabel("Einrichtungscode").FillAsync(session.Server.Services.GetRequiredService<SetupCode>().Current!);
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();
        await Expect(page).ToHaveTitleAsync("Neues Briefing – Weibel");
        await Expect(page.Locator("[data-server]")).ToHaveCountAsync(2);
        await shots.TakeAsync(page, "51-neues-briefing-ohne-schluessel", window: true);

        await page.GotoAsync("konto");
        await Interactive();
        await shots.TakeAsync(page, "52-konto-ohne-schluessel");
        await page.Locator("input#schluessel").FillAsync(FakeAnthropic.ValidKey);
        await page.GetByRole(AriaRole.Button, new() { Name = "Prüfen und speichern" }).ClickAsync();
        await Expect(page.GetByTestId("schluessel-maskiert")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "53-konto-mit-schluessel");

        await page.GotoAsync("konto/zwei-faktor");
        await shots.TakeAsync(page, "54-zwei-faktor-aus");
        await page.GetByRole(AriaRole.Button, new() { Name = "Einrichten" }).ClickAsync();
        await Expect(page.GetByTestId("qr-code")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "55-zwei-faktor-einrichten");
        var key = (await page.GetByTestId("schluessel").TextContentAsync())!.Replace(" ", string.Empty, StringComparison.Ordinal).Trim().ToUpperInvariant();
        await page.GetByLabel("Code aus der App").FillAsync(Totp.Code(key));
        await page.GetByRole(AriaRole.Button, new() { Name = "Bestätigen und einschalten" }).ClickAsync();
        await Expect(page.GetByTestId("wiederherstellungscodes")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "56-zwei-faktor-codes");
        await page.GotoAsync("konto/zwei-faktor");
        await shots.TakeAsync(page, "57-zwei-faktor-ein");

        await page.GotoAsync("verwaltung");
        await Interactive();
        await page.GetByLabel("E-Mail-Adresse").FillAsync("beat@example.ch");
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();
        await Expect(page.Locator("li[data-account]")).ToHaveCountAsync(2);
        await page.GetByLabel("E-Mail-Adresse").FillAsync("andrea@example.ch");
        await page.GetByRole(AriaRole.Button, new() { Name = "Konto anlegen" }).ClickAsync();
        await Expect(page.GetByTestId("einmal-passwort")).ToContainTextAsync("andrea@example.ch");
        var andreas = OneTimePassword().Match((await page.GetByTestId("einmal-passwort").TextContentAsync())!).Value;
        await shots.TakeAsync(page, "58-verwaltung-einmal-passwort");
        await page.Locator("li[data-account]", new() { HasText = "beat@example.ch" }).GetByRole(AriaRole.Button, new() { Name = "Löschen" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Alertdialog)).ToBeVisibleAsync();
        await shots.TakeAsync(page, "59-verwaltung-rueckfrage");
        await page.GetByRole(AriaRole.Alertdialog).GetByRole(AriaRole.Button, new() { Name = "Ja, löschen" }).ClickAsync();
        await Expect(page.Locator("li[data-account]")).ToHaveCountAsync(2);
        await shots.TakeAsync(page, "60-verwaltung");

        await page.Locator("header").GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).ClickAsync();
        await Expect(page).ToHaveTitleAsync("Anmelden – Weibel");
        await shots.TakeAsync(page, "61-anmelden");
        await page.GetByLabel("E-Mail-Adresse").FillAsync("andrea@example.ch");
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync("ein falsches Passwort");
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page.GetByTestId("anmeldung-fehler")).ToBeVisibleAsync();
        await shots.TakeAsync(page, "62-anmelden-fehler");
        await page.GetByLabel("E-Mail-Adresse").FillAsync("andrea@example.ch");
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync(andreas);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page).ToHaveTitleAsync("Passwort festlegen – Weibel");
        await shots.TakeAsync(page, "63-passwort-festlegen");
        await page.Locator("header").GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).ClickAsync();

        await page.GetByLabel("E-Mail-Adresse").FillAsync("sandro@example.ch");
        await page.GetByLabel("Passwort", new() { Exact = true }).FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/konto/anmelden/code"));
        await shots.TakeAsync(page, "64-code");
    }

    [GeneratedRegex(@"[A-Z0-9]{4}(-[A-Z0-9]{4}){3,}")]
    private static partial Regex OneTimePassword();

    /// <summary>Fills the form for the recorded appointment, starts the briefing and returns the id of its page.</summary>
    private static async Task<RunId> StartAsync(IPage page)
    {
        await page.GotoAsync("");
        await Expect(page.Locator("[data-server]")).ToHaveCountAsync(2);
        await page.Locator("#datum").FillAsync("2026-12-08");
        await page.Locator("#uhrzeit").FillAsync("10:00");
        await page.Locator("#startort").FillAsync("Muri bei Bern");
        await page.Locator("#thema").FillAsync("Ausbau Bahninfrastruktur");
        await page.GetByRole(AriaRole.Button, new() { Name = "Briefing erstellen" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(RunPage());
        Assert.True(RunId.TryParse(RunPage().Match(page.Url).Groups[1].Value, out var runId));
        return runId;
    }

    private static async Task<RunId> SaveAsync(RunFixture fixture, RunStatus status, string subject, int minutesAgo, string? message, int rejections = 0)
    {
        var created = RunFixture.Now.AddMinutes(-minutesAgo);
        var runId = RunId.New(new FixedTimeProvider(created));
        await fixture.Store.SaveAsync(
            new RunRecord(runId.Value, status, subject, RunFixture.Request.Appointment, "de", created, created.AddMinutes(2),
                new BudgetUsage(9, 18_000, 2_400, status == RunStatus.BudgetExceeded ? 1.52m : 0.66m, true), rejections, [], message),
            Token);
        return runId;
    }

    [GeneratedRegex(@"/runs/(\d{8}-\d{6}-[0-9a-f]{4})$")]
    private static partial Regex RunPage();

    /// <summary>A server with fake models, a browser page of the given size and a fixture of its own.</summary>
    private sealed class Session : IAsyncDisposable
    {
        private readonly IPlaywright playwright;
        private readonly IBrowser browser;
        private readonly WebUiServer server;

        private Session(RunFixture fixture, WebUiServer server, IPlaywright playwright, IBrowser browser, IPage page)
        {
            Fixture = fixture;
            this.server = server;
            this.playwright = playwright;
            this.browser = browser;
            Page = page;
        }

        public RunFixture Fixture { get; }

        public WebUiServer Server => server;

        public IPage Page { get; }

        public static async Task<Session> StartAsync(int width, int height, WebUiOptions? options = null)
        {
            var fixture = new RunFixture();
            var server = new WebUiServer(fixture, options);
            var (playwright, browser) = await Browsers.LaunchAsync();
            var page = await browser.NewPageAsync(new BrowserNewPageOptions
            {
                BaseURL = server.BaseAddress.ToString(),
                ViewportSize = new ViewportSize { Width = width, Height = height },
                IsMobile = width < 1024,
                HasTouch = width < 1024,
                Locale = "de-CH",
            });
            return new Session(fixture, server, playwright, browser, page);
        }

        public async ValueTask DisposeAsync()
        {
            await browser.DisposeAsync();
            playwright.Dispose();
            await server.DisposeAsync();
            await Fixture.DisposeAsync();
        }
    }

    /// <summary>Writes the screenshots of one width; skips the test without <c>WEIBEL_SCREENS=1</c>.</summary>
    private sealed class Shots
    {
        private readonly DirectoryInfo directory;
        private readonly int width;

        private Shots(DirectoryInfo directory, int width)
        {
            this.directory = directory;
            this.width = width;
        }

        public static Shots Start(int width)
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("WEIBEL_SCREENS") == "1", "Bildschirmfotos nur mit WEIBEL_SCREENS=1.");
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "Weibel.slnx")))
            {
                root = root.Parent;
            }

            Assert.NotNull(root);
            return new Shots(Directory.CreateDirectory(Path.Combine(root.FullName, "TestResults", "screens")), width);
        }

        /// <summary>The whole page, and with <paramref name="window"/> also what fits in the window.</summary>
        public async Task TakeAsync(IPage page, string name, bool window = false)
        {
            // The focus ring of the last click is no part of the design to accept.
            await page.EvaluateAsync("() => document.activeElement instanceof HTMLElement && document.activeElement.blur()");
            await PageChecks.CheckAsync(page, $"{name}, {width} Pixel");
            await page.ScreenshotAsync(new() { Path = Path.Combine(directory.FullName, $"{name}-{width}.png"), FullPage = true });
            if (window)
            {
                await page.ScreenshotAsync(new() { Path = Path.Combine(directory.FullName, $"{name}-{width}-fenster.png") });
            }
        }
    }
}
