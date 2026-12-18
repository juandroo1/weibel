using System.Net;

using AngleSharp.Html.Parser;

using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;

namespace Weibel.Web.Tests;

/// <summary>The two-factor sign-in with an authenticator app (spec 004, task 0.5; AK-8.1 to AK-8.6), against SQLite, without cost.</summary>
public class TwoFactorTests
{
    private const string Andrea = "andrea@example.ch";
    private const string Page = AccountPipeline.TwoFactorPath;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Signed in, two-factor switched on: the client, the key of the app and the recovery codes.</summary>
    internal static async Task<(AccountTestClient Client, string Key, string[] Codes)> SwitchedOnAsync(WebFactory web, string email = Andrea, bool admin = false)
    {
        await AccountTestClient.CreateAccountAsync(web, email, admin: admin);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(email);
        var key = await StartAsync(client);
        using var confirmed = await client.SubmitFormAsync(Page, "bestaetigen", new Dictionary<string, string> { ["Confirm.Code"] = Totp.Code(key) });
        var html = WebUtility.HtmlDecode(await confirmed.Content.ReadAsStringAsync(Token));
        var codes = new HtmlParser().ParseDocument(html).QuerySelectorAll("[data-testid=wiederherstellungscodes] li").Select(item => item.TextContent.Trim()).ToArray();
        Assert.Equal(AccountService.RecoveryCodeCount, codes.Length);
        return (client, key, codes);
    }

    private static async Task<string> StartAsync(AccountTestClient client)
    {
        using var started = await client.SubmitFormAsync(Page, "einrichten");
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var document = new HtmlParser().ParseDocument(await started.Content.ReadAsStringAsync(Token));
        Assert.StartsWith("data:image/svg+xml;base64,", document.QuerySelector("[data-testid=qr-code]")!.GetAttribute("src"), StringComparison.Ordinal);
        return document.QuerySelector("[data-testid=schluessel]")!.TextContent.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
    }

    private static async Task<HttpResponseMessage> CodeAsync(AccountTestClient client, string code, bool recovery = false) =>
        await client.SubmitAsync(AccountPipeline.CodePath + (recovery ? "?wiederherstellung=true" : string.Empty), new Dictionary<string, string> { ["Input.Code"] = code });

    private static Task<WeibelUser?> FindAsync(WebFactory web, string email = Andrea) => AccountTestClient.WithUsersAsync(web, users => users.FindByEmailAsync(email));

    [Fact]
    public async Task Switching_on_shows_qr_code_and_key_and_takes_effect_only_with_a_code_of_the_app()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);

        var off = await client.PageAsync(Page);
        Assert.Contains("ausgeschaltet", off, StringComparison.Ordinal);
        var key = await StartAsync(client);
        Assert.Matches("^[A-Z2-7]{32}$", key);

        // A reload shows the same key; not yet on.
        Assert.Contains(AuthenticatorQr.Readable(key), await client.PageAsync(Page), StringComparison.Ordinal);
        Assert.False((await FindAsync(web))!.TwoFactorEnabled);

        using (var wrong = await client.SubmitFormAsync(Page, "bestaetigen", new Dictionary<string, string> { ["Confirm.Code"] = Totp.Wrong(key) }))
        {
            Assert.Contains(TwoFactor.WrongCode, WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync(Token)), StringComparison.Ordinal);
        }

        Assert.False((await FindAsync(web))!.TwoFactorEnabled);

        using var right = await client.SubmitFormAsync(Page, "bestaetigen", new Dictionary<string, string> { ["Confirm.Code"] = Totp.Code(key) });
        var html = WebUtility.HtmlDecode(await right.Content.ReadAsStringAsync(Token));
        Assert.Contains("Die Zwei-Faktor-Anmeldung ist eingeschaltet.", html, StringComparison.Ordinal);
        Assert.True((await FindAsync(web))!.TwoFactorEnabled);

        // The session stays valid although the security stamp changed; the codes are shown only once.
        var after = await client.PageAsync(Page);
        Assert.Contains("eingeschaltet", after, StringComparison.Ordinal);
        Assert.Contains($"Noch {AccountService.RecoveryCodeCount} von {AccountService.RecoveryCodeCount}", after, StringComparison.Ordinal);
        Assert.DoesNotContain("data-testid=\"wiederherstellungscodes\"", after, StringComparison.Ordinal);
        Assert.Contains("eingeschaltet", await client.PageAsync("/konto"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_qr_code_carries_issuer_address_and_key()
    {
        Assert.Equal("otpauth://totp/Weibel:andrea%40example.ch?secret=ABCDEFGH&issuer=Weibel&digits=6", AuthenticatorQr.Uri(Andrea, "ABCDEFGH"));
        Assert.Equal("abcd efgh ij", AuthenticatorQr.Readable("ABCDEFGHIJ"));
        var svg = AuthenticatorQr.Svg(AuthenticatorQr.Uri(Andrea, "ABCDEFGH"));
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Key_and_recovery_codes_are_not_stored_as_plain_text()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (_, key, codes) = await SwitchedOnAsync(web);

        await using var connection = new SqliteConnection($"Data Source={Path.Combine(fixture.Data.FullName, WeibelDbContext.FileName)};Pooling=False");
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT group_concat(Value, '|') FROM AspNetUserTokens";
        var stored = (string)(await command.ExecuteScalarAsync(Token))!;

        Assert.DoesNotContain(key, stored, StringComparison.OrdinalIgnoreCase);
        Assert.All(codes, code => Assert.DoesNotContain(code, stored, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Sign_in_asks_for_a_code_after_the_password_and_returns_to_the_page()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (_, key, _) = await SwitchedOnAsync(web);
        var client = new AccountTestClient(web);

        using var password = await client.SubmitAsync(AccountStore.SignInPath + "?ReturnUrl=%2Fruns", new Dictionary<string, string> { ["Input.Email"] = Andrea, ["Input.Password"] = AccountTestClient.Password });
        Assert.Equal(HttpStatusCode.Redirect, password.StatusCode);
        var codePage = password.Headers.Location!.PathAndQuery;
        Assert.StartsWith(AccountPipeline.CodePath + "?ReturnUrl=%2Fruns", codePage, StringComparison.Ordinal);
        Assert.Null(client.SessionCookie);

        // Not yet signed in: other pages still lead to the sign-in.
        using (var runs = await client.Http.GetAsync("/runs", Token))
        {
            Assert.Equal(HttpStatusCode.Redirect, runs.StatusCode);
            Assert.Contains(AccountStore.SignInPath, runs.Headers.Location!.OriginalString, StringComparison.Ordinal);
        }

        using (var wrong = await CodeAsync(client, Totp.Wrong(key)))
        {
            Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
            Assert.Contains(SignInCode.WrongCode, WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync(Token)), StringComparison.Ordinal);
        }

        var page = await client.PageAsync(codePage);
        var fields = AccountTestClient.HiddenFields(page);
        fields["Input.Code"] = Totp.Code(key)[..3] + " " + Totp.Code(key)[3..];
        using var right = await client.Http.PostAsync(codePage, new FormUrlEncodedContent(fields), Token);
        Assert.Equal(HttpStatusCode.Redirect, right.StatusCode);
        Assert.Equal("/runs", right.Headers.Location!.PathAndQuery);
        Assert.NotNull(client.SessionCookie);
        Assert.Equal(0, (await FindAsync(web))!.AccessFailedCount);
    }

    [Fact]
    public async Task A_recovery_code_signs_in_once()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (_, _, codes) = await SwitchedOnAsync(web);

        var first = new AccountTestClient(web);
        using (await first.SignInAsync(Andrea))
        {
        }

        using (var used = await CodeAsync(first, codes[0].ToLowerInvariant(), recovery: true))
        {
            Assert.Equal(HttpStatusCode.Redirect, used.StatusCode);
        }

        Assert.NotNull(first.SessionCookie);
        Assert.Contains($"Noch {AccountService.RecoveryCodeCount - 1} von", await first.PageAsync(Page), StringComparison.Ordinal);

        var second = new AccountTestClient(web);
        using (await second.SignInAsync(Andrea))
        {
        }

        using var again = await CodeAsync(second, codes[0], recovery: true);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Null(second.SessionCookie);
    }

    [Fact]
    public async Task Five_wrong_codes_lock_the_account()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (_, key, _) = await SwitchedOnAsync(web);
        var client = new AccountTestClient(web);
        using (await client.SignInAsync(Andrea))
        {
        }

        string? last = null;
        for (var attempt = 0; attempt < AccountStore.MaxFailedAttempts; attempt++)
        {
            using var wrong = await CodeAsync(client, Totp.Wrong(key));
            last = WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync(Token));
        }

        Assert.Contains(SignIn.Locked, last, StringComparison.Ordinal);
        Assert.True(await AccountTestClient.WithUsersAsync(web, async users => await users.IsLockedOutAsync((await users.FindByEmailAsync(Andrea))!)));
    }

    [Fact]
    public async Task The_code_page_without_the_password_leads_to_the_sign_in()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var page = await client.Http.GetAsync(AccountPipeline.CodePath, Token);

        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Contains(AccountStore.SignInPath.TrimStart('/'), page.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_two_factor_the_password_alone_signs_in()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var response = await client.SignInAsync(Andrea);

        Assert.Equal("/", response.Headers.Location!.PathAndQuery);
        Assert.NotNull(client.SessionCookie);
    }

    [Fact]
    public async Task New_recovery_codes_need_a_valid_code_and_replace_the_old_ones()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (client, key, codes) = await SwitchedOnAsync(web);

        using (var wrong = await client.SubmitFormAsync(Page, "neue-codes", new Dictionary<string, string> { ["Renew.Code"] = Totp.Wrong(key) }))
        {
            Assert.Contains(TwoFactor.WrongCode, WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync(Token)), StringComparison.Ordinal);
        }

        using var right = await client.SubmitFormAsync(Page, "neue-codes", new Dictionary<string, string> { ["Renew.Code"] = Totp.Code(key) });
        var html = WebUtility.HtmlDecode(await right.Content.ReadAsStringAsync(Token));
        var fresh = new HtmlParser().ParseDocument(html).QuerySelectorAll("[data-testid=wiederherstellungscodes] li").Select(item => item.TextContent.Trim()).ToArray();
        Assert.Equal(AccountService.RecoveryCodeCount, fresh.Length);
        Assert.Empty(fresh.Intersect(codes));

        var other = new AccountTestClient(web);
        using (await other.SignInAsync(Andrea))
        {
        }

        using var old = await CodeAsync(other, codes[1], recovery: true);
        Assert.Null(other.SessionCookie);
    }

    [Fact]
    public async Task Switching_off_needs_a_valid_code_also_a_recovery_code_and_then_the_password_suffices()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (client, key, codes) = await SwitchedOnAsync(web);

        using (var wrong = await client.SubmitFormAsync(Page, "ausschalten", new Dictionary<string, string> { ["Disable.Code"] = Totp.Wrong(key) }))
        {
            Assert.Contains(TwoFactor.WrongCode, WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync(Token)), StringComparison.Ordinal);
        }

        Assert.True((await FindAsync(web))!.TwoFactorEnabled);

        using (var off = await client.SubmitFormAsync(Page, "ausschalten", new Dictionary<string, string> { ["Disable.Code"] = codes[2] }))
        {
            Assert.Contains("Die Zwei-Faktor-Anmeldung ist ausgeschaltet.", WebUtility.HtmlDecode(await off.Content.ReadAsStringAsync(Token)), StringComparison.Ordinal);
        }

        Assert.False((await FindAsync(web))!.TwoFactorEnabled);
        Assert.Null(await AccountTestClient.WithUsersAsync(web, async users => await users.GetAuthenticatorKeyAsync((await users.FindByEmailAsync(Andrea))!)));
        Assert.Equal(0, await AccountTestClient.WithUsersAsync(web, async users => await users.CountRecoveryCodesAsync((await users.FindByEmailAsync(Andrea))!)));

        // Still signed in; and the next sign-in needs only the password.
        Assert.Contains("ausgeschaltet", await client.PageAsync(Page), StringComparison.Ordinal);
        var other = new AccountTestClient(web);
        await other.SignedInAsync(Andrea);
        Assert.NotNull(other.SessionCookie);
    }

    [Fact]
    public async Task An_administrator_resets_it_and_the_person_signs_in_with_the_password()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var administrator = await AccountTestClient.CreateAccountAsync(web, "admin@example.ch", admin: true);
        var (client, _, _) = await SwitchedOnAsync(web);
        var admin = web.Services.GetRequiredService<AccountAdmin>();
        var actor = await AccountAdminTests.PrincipalAsync(web, administrator);
        var andrea = (await FindAsync(web))!;

        var row = (await admin.ListAsync(actor))!.Single(account => account.Email == Andrea);
        Assert.True(row.TwoFactor);

        Assert.True((await admin.ResetTwoFactorAsync(actor, andrea.Id)).Succeeded);

        Assert.False((await admin.ListAsync(actor))!.Single(account => account.Email == Andrea).TwoFactor);
        using (var ended = await client.Http.GetAsync("/", Token))
        {
            Assert.Equal(HttpStatusCode.Redirect, ended.StatusCode);
        }

        var again = new AccountTestClient(web);
        await again.SignedInAsync(Andrea);
        Assert.NotNull(again.SessionCookie);
        Assert.Contains("ausgeschaltet", await again.PageAsync(Page), StringComparison.Ordinal);

        // Not for the own account.
        Assert.Equal(AccountAdmin.Self, (await admin.ResetTwoFactorAsync(actor, administrator.Id)).Error);
    }

    [Fact]
    public async Task The_pages_avoid_technical_words()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (client, key, _) = await SwitchedOnAsync(web);
        Assert.Empty(Blocklist.Words(await client.PageAsync(Page)));

        var other = new AccountTestClient(web);
        using var password = await other.SignInAsync(Andrea);
        Assert.Empty(Blocklist.Words(await other.PageAsync(AccountPipeline.CodePath)));
        Assert.Empty(Blocklist.Words(await other.PageAsync(AccountPipeline.CodePath + "?wiederherstellung=true")));
        Assert.NotEmpty(key);
    }
}
