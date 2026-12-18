using System.Net;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>
/// The points of the security checklist (spec 004, plan.md, section 9; AK-9.1) that the tests of the earlier tasks did
/// not cover yet; the mapping of every point is in docs/sicherheit-004.md. Against SQLite, without cost.
/// </summary>
public class SecurityTests
{
    private const string Andrea = "andrea@example.ch";
    private const string Beat = "beat@example.ch";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Passwords_need_twelve_characters_without_rules_of_complexity_and_are_stored_with_salt()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var options = web.Services.GetRequiredService<IOptions<IdentityOptions>>().Value.Password;

        Assert.Equal(12, options.RequiredLength);
        Assert.False(options.RequireDigit);
        Assert.False(options.RequireLowercase);
        Assert.False(options.RequireUppercase);
        Assert.False(options.RequireNonAlphanumeric);
        Assert.True(options.RequiredUniqueChars <= 1);

        await using var scope = web.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
        Assert.False((await users.CreateAsync(new WeibelUser { UserName = "kurz@example.ch", Email = "kurz@example.ch" }, "elfzeichen1")).Succeeded);
        const string plain = "nurkleinbuchstaben";
        var first = new WeibelUser { UserName = Andrea, Email = Andrea };
        var second = new WeibelUser { UserName = Beat, Email = Beat };
        Assert.True((await users.CreateAsync(first, plain)).Succeeded);
        Assert.True((await users.CreateAsync(second, plain)).Succeeded);

        // Same password, different hashes: format V3 of identity (PBKDF2 with a random salt per hash).
        Assert.NotEqual(first.PasswordHash, second.PasswordHash);
        Assert.DoesNotContain(plain, first.PasswordHash!, StringComparison.Ordinal);
        Assert.Equal(0x01, Convert.FromBase64String(first.PasswordHash!)[0]);
    }

    [Fact]
    public async Task Every_sign_in_starts_a_new_session_and_a_planted_cookie_never_becomes_one()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);

        // No session before the sign-in that could be taken over, and every sign-in issues its own.
        var first = new AccountTestClient(web);
        await first.PageAsync(AccountStore.SignInPath);
        Assert.Null(first.SessionCookie);
        await first.SignedInAsync(Andrea);
        var second = new AccountTestClient(web);
        await second.SignedInAsync(Andrea);
        Assert.NotEqual(first.SessionCookie, second.SessionCookie);

        // A value planted by someone else before the sign-in is replaced and never gets access.
        const string planted = "vom-angreifer-gesetzt";
        var victim = new AccountTestClient(web);
        victim.Cookies.Add(victim.Http.BaseAddress!, new Cookie(AccountStore.CookieName, planted));
        await victim.SignedInAsync(Andrea);

        Assert.NotEqual(planted, victim.SessionCookie);
        Assert.Contains(Andrea, await victim.PageAsync(AccountPipeline.AccountPath), StringComparison.Ordinal);
        using var withPlanted = await AccountTestClient.WithCookie(web, planted).GetAsync(AccountPipeline.AccountPath, Token);
        Assert.Equal(HttpStatusCode.Redirect, withPlanted.StatusCode);
        Assert.Contains(AccountStore.SignInPath, withPlanted.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_form_of_the_accounts_without_the_antiforgery_token_gets_400()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);

        // Before the first account: the setup.
        Assert.Equal(HttpStatusCode.BadRequest, await PostWithoutTokenAsync(client, AccountPipeline.SetupPath, "einrichtung", new()
        {
            ["Input.Email"] = Andrea,
            ["Input.Password"] = AccountTestClient.Password,
            ["Input.Repeat"] = AccountTestClient.Password,
            ["Input.Code"] = "ABCD-EFGH-JKLM",
        }));
        Assert.Equal(0, await AccountTestClient.WithUsersAsync(web, users => Task.FromResult(users.Users.Count())));

        await AccountTestClient.CreateAccountAsync(web, Andrea);
        Assert.Equal(HttpStatusCode.BadRequest, await PostWithoutTokenAsync(client, AccountPipeline.CodePath, "code", new() { ["Input.Code"] = "123456" }));
        await client.SignedInAsync(Andrea);
        Assert.Equal(HttpStatusCode.BadRequest, await PostWithoutTokenAsync(client, AccountPipeline.PasswordPath, "passwort", new()
        {
            ["Input.Current"] = AccountTestClient.Password,
            ["Input.Next"] = "ein neues langes Passwort",
            ["Input.Repeat"] = "ein neues langes Passwort",
        }));
        Assert.Equal(HttpStatusCode.BadRequest, await PostWithoutTokenAsync(client, AccountPipeline.TwoFactorPath, "einrichten", []));

        // Nothing changed: the password is the old one, two-factor stays off.
        await new AccountTestClient(web).SignedInAsync(Andrea);
        Assert.False((await AccountTestClient.WithUsersAsync(web, users => users.FindByEmailAsync(Andrea)))!.TwoFactorEnabled);
    }

    private static async Task<HttpStatusCode> PostWithoutTokenAsync(AccountTestClient client, string path, string handler, Dictionary<string, string> fields)
    {
        fields["_handler"] = handler;
        using var response = await client.Http.PostAsync(path, new FormUrlEncodedContent(fields), Token);
        return response.StatusCode;
    }

    [Fact]
    public async Task Codes_of_the_app_count_within_two_time_steps_and_not_beyond()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var (_, key, _) = await TwoFactorTests.SwitchedOnAsync(web);

        // Ten attempts a minute per address (switching on used three): one code page for both rejected codes.
        foreach (var steps in new[] { -2, 2 })
        {
            var (client, codePage) = await PasswordAsync(web);
            Assert.Equal(HttpStatusCode.Redirect, await CodeAsync(client, codePage, key, steps));
        }

        var (rejected, page) = await PasswordAsync(web);
        foreach (var steps in new[] { -3, 3 })
        {
            Assert.Equal(HttpStatusCode.OK, await CodeAsync(rejected, page, key, steps));
        }

        Assert.Null(rejected.SessionCookie);
    }

    private static async Task<(AccountTestClient Client, string CodePage)> PasswordAsync(WebFactory web)
    {
        var client = new AccountTestClient(web);
        using var password = await client.SignInAsync(Andrea);
        Assert.Equal(HttpStatusCode.Redirect, password.StatusCode);
        return (client, password.Headers.Location!.PathAndQuery);
    }

    /// <summary>
    /// The code of the app <paramref name="steps"/> time steps away from now. Identity checks against the real clock
    /// (a fixed clock is not possible), so the code is computed at least 3 seconds before a step ends.
    /// </summary>
    private static async Task<HttpStatusCode> CodeAsync(AccountTestClient client, string codePage, string key, int steps)
    {
        var fields = AccountTestClient.HiddenFields(await client.PageAsync(codePage));
        var left = 30 - (DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 30);
        if (left < 3)
        {
            await Task.Delay(TimeSpan.FromSeconds(left + 0.2), Token);
        }

        fields["Input.Code"] = Totp.Code(key, DateTimeOffset.UtcNow.AddSeconds(steps * 30));
        using var response = await client.Http.PostAsync(codePage, new FormUrlEncodedContent(fields), Token);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            Assert.Contains(SignInCode.WrongCode, await response.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        }

        return response.StatusCode;
    }

    [Fact]
    public async Task Guessing_the_current_password_or_a_code_with_a_session_is_limited_too()
    {
        foreach (var (path, form, fields) in new (string, string, Dictionary<string, string>)[]
        {
            (AccountPipeline.PasswordPath, "passwort", new() { ["Input.Current"] = "ein falsches Passwort", ["Input.Next"] = "ein neues langes Passwort", ["Input.Repeat"] = "ein neues langes Passwort" }),
            (AccountPipeline.TwoFactorPath, "ausschalten", new() { ["Disable.Code"] = "000000" }),
        })
        {
            await using var fixture = new RunFixture();
            await using var web = AccountTestClient.Accounts(fixture);
            var client = path == AccountPipeline.TwoFactorPath ? (await TwoFactorTests.SwitchedOnAsync(web)).Client : await SignedInAsync(web);
            var statuses = new List<HttpStatusCode>();
            for (var attempt = 0; attempt <= AccountPipeline.AttemptsPerMinute; attempt++)
            {
                using var response = await client.SubmitFormAsync(path, form, fields);
                statuses.Add(response.StatusCode);
            }

            // The sign-in of the test and the switching on count too: the limit is per address and minute.
            Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
            Assert.DoesNotContain(HttpStatusCode.BadRequest, statuses);
        }
    }

    private static async Task<AccountTestClient> SignedInAsync(WebFactory web)
    {
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);
        return client;
    }

    [Fact]
    public async Task The_pages_of_the_accounts_send_the_security_headers()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);
        var paths = new List<string> { AccountPipeline.SetupPath };
        AssertHeaders(await client.Http.GetAsync(AccountPipeline.SetupPath, Token));

        await AccountTestClient.CreateAccountAsync(web, Andrea, admin: true);
        foreach (var path in new[] { AccountStore.SignInPath, AccountPipeline.CodePath })
        {
            AssertHeaders(await client.Http.GetAsync(path, Token));
        }

        await client.SignedInAsync(Andrea);
        foreach (var path in new[] { AccountPipeline.AccountPath, AccountPipeline.PasswordPath, AccountPipeline.TwoFactorPath, "/verwaltung", "/runs", "/" })
        {
            using var response = await client.Http.GetAsync(path, Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertHeaders(response);
        }
    }

    private static void AssertHeaders(HttpResponseMessage response)
    {
        using (response)
        {
            var policy = string.Join(", ", response.Headers.GetValues("Content-Security-Policy"));
            Assert.Contains(SecurityHeaders.ContentSecurityPolicy, policy, StringComparison.Ordinal);
            Assert.DoesNotContain("unsafe-inline", policy, StringComparison.Ordinal);
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        }
    }
}
