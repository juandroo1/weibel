using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;

using Bunit;

using Microsoft.Extensions.DependencyInjection;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;

namespace Weibel.Web.Tests;

/// <summary>The page «Verwaltung» (spec 004, task 0.4): access over HTTP, actions with bUnit, without cost.</summary>
public sealed partial class AdministrationPageTests : IAsyncDisposable
{
    private const string Admin = "admin@example.ch";
    private const string Andrea = "andrea@example.ch";
    private const string Path = "/verwaltung";

    private readonly RunFixture fixture = new();
    private readonly BunitContext context = new();
    private WebFactory? web;

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        if (web is not null)
        {
            await web.DisposeAsync();
        }

        await fixture.DisposeAsync();
    }

    [GeneratedRegex("[A-Z2-9]{4}(-[A-Z2-9]{4}){4}")]
    private static partial Regex OneTimePassword();

    [Fact]
    public async Task Only_administrators_reach_the_administration_others_get_404()
    {
        web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Admin, admin: true);
        await AccountTestClient.CreateAccountAsync(web, Andrea);

        using var anonymous = await new AccountTestClient(web).Http.GetAsync(Path, Token);
        Assert.Equal(AccountStore.SignInPath, anonymous.Headers.Location?.AbsolutePath);

        var user = new AccountTestClient(web);
        await user.SignedInAsync(Andrea);
        using var forUser = await user.Http.GetAsync(Path, Token);
        Assert.Equal(HttpStatusCode.NotFound, forUser.StatusCode);
        Assert.DoesNotContain(">Verwaltung</a>", await user.PageAsync("/"), StringComparison.Ordinal);

        var admin = new AccountTestClient(web);
        await admin.SignedInAsync(Admin);
        var page = await admin.PageAsync(Path);
        Assert.Contains("<title>Verwaltung – Weibel</title>", page, StringComparison.Ordinal);
        Assert.Contains($"data-account=\"{Andrea}\"", page, StringComparison.Ordinal);
        Assert.Contains(">Verwaltung</a>", await admin.PageAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_accounts_there_is_no_administration()
    {
        await using var local = new WebFactory(fixture);

        using var response = await new AccountTestClient(local).Http.GetAsync(Path, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<IRenderedComponent<Administration>> RenderAsync(bool twoFactor = false)
    {
        web ??= AccountTestClient.Accounts(fixture);
        var administrator = await AccountTestClient.CreateAccountAsync(web, Admin, admin: true);
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        if (twoFactor)
        {
            await AccountTestClient.WithUsersAsync(web, async users => await users.SetTwoFactorEnabledAsync((await users.FindByIdAsync(andrea.Id))!, true));
        }

        var principal = await AccountAdminTests.PrincipalAsync(web, administrator);

        context.Services.AddSingleton(web.Services.GetRequiredService<AccountAdmin>());
        context.Services.AddSingleton(TimeProvider.System);
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.AddAuthorization()
            .SetAuthorized(Admin)
            .SetRoles(WeibelRoles.Administrator)
            .SetClaims([.. principal.Claims.Where(claim => claim.Type == ClaimTypes.NameIdentifier)]);
        var page = context.Render<Administration>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("li[data-account]").Count));
        return page;
    }

    private static AngleSharp.Dom.IElement Account(IRenderedComponent<Administration> page, string email) =>
        page.Find($"li[data-account='{email}']");

    private static void Click(AngleSharp.Dom.IElement scope, string text) =>
        scope.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == text).Click();

    [Fact]
    public async Task The_list_shows_role_state_key_and_last_sign_in_and_nothing_of_briefings()
    {
        var page = await RenderAsync();

        var andrea = Account(page, Andrea);
        Assert.Equal("Benutzer", andrea.QuerySelector("[data-testid=rolle]")!.TextContent);
        Assert.Equal("aktiv", andrea.QuerySelector("[data-testid=kontostatus]")!.TextContent);
        Assert.Contains("API-Schlüssel: nicht hinterlegt", andrea.TextContent, StringComparison.Ordinal);
        Assert.Contains("Letzte Anmeldung: noch nie", andrea.TextContent, StringComparison.Ordinal);
        Assert.Equal("ausgeschaltet", andrea.QuerySelector("[data-testid=zwei-faktor]")!.TextContent);
        Assert.DoesNotContain(andrea.QuerySelectorAll("button"), button => button.TextContent.Contains("Zwei-Faktor", StringComparison.Ordinal));
        var self = Account(page, Admin);
        Assert.Contains("(du)", self.TextContent, StringComparison.Ordinal);
        Assert.Empty(self.QuerySelectorAll("button"));
        Assert.NotNull(self.QuerySelector("[data-testid=letzter-administrator]"));
        Assert.DoesNotContain("USD", page.Markup, StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Markup));
    }

    [Fact]
    public async Task A_new_account_shows_its_one_time_password_once()
    {
        var page = await RenderAsync();

        page.Find("#neu-email").Change("neu@example.ch");
        var administrator = page.FindAll("input[type=radio]").Single(radio => radio.GetAttribute("value") is "true" or "True");
        administrator.Change(administrator.GetAttribute("value"));
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll("li[data-account]").Count));
        var notice = page.Find("[data-testid=einmal-passwort]");
        Assert.Contains("Konto für neu@example.ch angelegt", notice.TextContent, StringComparison.Ordinal);
        var password = OneTimePassword().Match(notice.TextContent).Value;
        Assert.NotEmpty(password);
        Assert.Equal("Administrator", Account(page, "neu@example.ch").QuerySelector("[data-testid=rolle]")!.TextContent);
        Assert.Equal(string.Empty, page.Find("#neu-email").GetAttribute("value") ?? string.Empty);

        // Shown only now: the page opened again does not know it.
        var again = context.Render<Administration>();
        again.WaitForAssertion(() => Assert.Equal(3, again.FindAll("li[data-account]").Count));
        Assert.Empty(again.FindAll("[data-testid=einmal-passwort]"));
        Assert.DoesNotContain(password, again.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_address_with_an_account_gets_the_message_at_the_field()
    {
        var page = await RenderAsync();

        page.Find("#neu-email").Change(Andrea);
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Für diese E-Mail-Adresse gibt es schon ein Konto.", page.Find("#neu-email-fehler").TextContent, StringComparison.Ordinal));
        Assert.Contains("neu-email-fehler", page.Find("#neu-email").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=einmal-passwort]"));
    }

    [Fact]
    public async Task Locking_shows_the_state_and_offers_unlocking()
    {
        var page = await RenderAsync();

        Click(Account(page, Andrea), "Sperren");

        page.WaitForAssertion(() => Assert.Equal("gesperrt", Account(page, Andrea).QuerySelector("[data-testid=kontostatus]")!.TextContent));
        Click(Account(page, Andrea), "Entsperren");
        page.WaitForAssertion(() => Assert.Equal("aktiv", Account(page, Andrea).QuerySelector("[data-testid=kontostatus]")!.TextContent));
    }

    [Fact]
    public async Task A_new_one_time_password_is_shown_for_the_account()
    {
        var page = await RenderAsync();

        Click(Account(page, Andrea), "Neues Einmal-Passwort");

        page.WaitForAssertion(() => Assert.Contains($"Neues Einmal-Passwort für {Andrea}", page.Find("[data-testid=einmal-passwort]").TextContent, StringComparison.Ordinal));
        Assert.Matches(OneTimePassword(), page.Find("[data-testid=einmal-passwort]").TextContent);
    }

    [Fact]
    public async Task Two_factor_is_shown_per_account_and_an_administrator_resets_it()
    {
        var page = await RenderAsync(twoFactor: true);

        Assert.Equal("eingeschaltet", Account(page, Andrea).QuerySelector("[data-testid=zwei-faktor]")!.TextContent);
        Click(Account(page, Andrea), "Zwei-Faktor zurücksetzen");

        page.WaitForAssertion(() => Assert.Equal("ausgeschaltet", Account(page, Andrea).QuerySelector("[data-testid=zwei-faktor]")!.TextContent));
        Assert.False((await AccountTestClient.WithUsersAsync(web!, users => users.FindByEmailAsync(Andrea)))!.TwoFactorEnabled);
    }

    [Fact]
    public async Task Deleting_asks_first_and_keeps_the_account_on_keep()
    {
        var page = await RenderAsync();

        Click(Account(page, Andrea), "Löschen");
        var question = page.Find("[role=alertdialog]");
        Assert.Contains($"Konto {Andrea} wirklich löschen?", question.TextContent, StringComparison.Ordinal);
        Assert.Contains("alle Briefings dieses Kontos werden mit gelöscht", question.TextContent, StringComparison.Ordinal);
        Click(question, "Behalten");
        Assert.Empty(page.FindAll("[role=alertdialog]"));
        Assert.Equal(2, page.FindAll("li[data-account]").Count);

        Click(Account(page, Andrea), "Löschen");
        Click(page.Find("[role=alertdialog]"), "Ja, löschen");

        page.WaitForAssertion(() => Assert.Single(page.FindAll("li[data-account]")));
        Assert.Null(await AccountTestClient.WithUsersAsync(web!, users => users.FindByEmailAsync(Andrea)));
    }
}
