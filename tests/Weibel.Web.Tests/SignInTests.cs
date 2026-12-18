using System.Net;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;

namespace Weibel.Web.Tests;

/// <summary>Setup, sign-in, sign-out and password of the mode accounts (spec 004, task 0.3; AK-1.1 to AK-1.6), without cost.</summary>
public partial class SignInTests
{
    private const string Andrea = "andrea@example.ch";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static Dictionary<string, string> SetupFields(string? code, string password = AccountTestClient.Password, string? repeat = null) => new()
    {
        ["Input.Email"] = Andrea,
        ["Input.Password"] = password,
        ["Input.Repeat"] = repeat ?? password,
        ["Input.Code"] = code ?? string.Empty,
    };

    [GeneratedRegex("^[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{4}-[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{4}-[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{4}$")]
    private static partial Regex SetupCodeFormat();

    [Fact]
    public async Task Without_an_account_every_page_leads_to_the_setup_with_a_code_from_the_log()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);

        using var start = await client.Http.GetAsync("/", Token);
        using var signIn = await client.Http.GetAsync(start.Headers.Location, Token);

        Assert.Equal(AccountStore.SignInPath, start.Headers.Location?.AbsolutePath);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.Equal(AccountPipeline.SetupPath, signIn.Headers.Location?.AbsolutePath);
        Assert.Contains("<title>Ersteinrichtung – Weibel</title>", await client.PageAsync(AccountPipeline.SetupPath), StringComparison.Ordinal);
        Assert.Matches(SetupCodeFormat(), web.Services.GetRequiredService<SetupCode>().Current);
    }

    [Fact]
    public async Task The_setup_creates_the_first_administrator_signs_in_and_is_gone_afterwards()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);
        var code = web.Services.GetRequiredService<SetupCode>().Current!;

        using var response = await client.SubmitAsync(AccountPipeline.SetupPath, SetupFields(code.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal)));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.AbsolutePath);
        Assert.Contains("Neues Briefing", await client.PageAsync("/"), StringComparison.Ordinal);
        await AccountTestClient.WithUsersAsync(web, async users =>
        {
            var user = await users.FindByEmailAsync(Andrea);
            Assert.NotNull(user);
            Assert.True(await users.IsInRoleAsync(user, WeibelRoles.Administrator));
            Assert.DoesNotContain(AccountTestClient.Password, user.PasswordHash, StringComparison.Ordinal);
            Assert.NotNull(user.LastSignInAt);
            return true;
        });
        Assert.Null(web.Services.GetRequiredService<SetupCode>().Current);

        using var again = await new AccountTestClient(web).Http.GetAsync(AccountPipeline.SetupPath, Token);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.DoesNotContain("Hauptnavigation", await again.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AAAA-BBBB-CCCC", null, Setup.WrongCode)]
    [InlineData(null, "zu kurz", "Das Passwort braucht mindestens 12 Zeichen.")]
    [InlineData(null, null, "Die beiden Passwörter sind nicht gleich.")]
    public async Task The_setup_without_the_code_or_a_good_password_creates_no_account(string? code, string? password, string message)
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);
        var fields = SetupFields(
            code ?? web.Services.GetRequiredService<SetupCode>().Current,
            password ?? AccountTestClient.Password,
            password is null && code is null ? "ein anderes Passwort 42" : null);

        using var response = await client.SubmitAsync(AccountPipeline.SetupPath, fields);
        var html = await response.Content.ReadAsStringAsync(Token).Decoded();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, html, StringComparison.Ordinal);
        Assert.DoesNotContain(AccountTestClient.Password, html, StringComparison.Ordinal);
        Assert.False(await AccountTestClient.WithUsersAsync(web, users => Task.FromResult(users.Users.Any())));
        Assert.NotNull(web.Services.GetRequiredService<SetupCode>().Current);
    }

    [Fact]
    public async Task With_an_account_the_start_creates_no_setup_code()
    {
        await using var fixture = new RunFixture();
        await using (var first = AccountTestClient.Accounts(fixture))
        {
            await AccountTestClient.CreateAccountAsync(first, Andrea, admin: true);
        }

        await using var second = AccountTestClient.Accounts(fixture);
        _ = second.CreateClient();

        Assert.Null(second.Services.GetRequiredService<SetupCode>().Current);
    }

    [Fact]
    public void The_setup_code_ignores_case_spaces_and_dashes()
    {
        var code = new SetupCode();
        Assert.False(code.Matches("ABCD-EFGH-JKMN"));

        var current = code.Create();

        Assert.True(code.Matches(current));
        Assert.True(code.Matches(" " + current.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal) + " "));
        Assert.False(code.Matches(current[..^1]));
        Assert.False(code.Matches(null));
        Assert.DoesNotContain(current, character => "01ILO".Contains(character, StringComparison.Ordinal));
        code.Clear();
        Assert.False(code.Matches(current));
    }

    [Fact]
    public async Task The_sign_in_leads_back_to_the_requested_page()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var runs = await client.Http.GetAsync("/runs", Token);
        Assert.Equal("?ReturnUrl=%2Fruns", runs.Headers.Location?.Query);

        using var response = await client.SignInAsync(Andrea, path: runs.Headers.Location!.PathAndQuery);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/runs", response.Headers.Location?.AbsolutePath);
        Assert.Contains("<title>Briefings – Weibel</title>", await client.PageAsync("/runs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://andere-seite.example/")]
    [InlineData("//andere-seite.example/")]
    [InlineData("/\\andere-seite.example/")]
    [InlineData("javascript:alert(1)")]
    public async Task The_sign_in_never_leads_to_another_site(string returnUrl)
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var response = await client.SignInAsync(Andrea, path: $"{AccountStore.SignInPath}?ReturnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("localhost", response.Headers.Location!.IsAbsoluteUri ? response.Headers.Location.Host : "localhost");
        Assert.Equal("/", response.Headers.Location.IsAbsoluteUri ? response.Headers.Location.AbsolutePath : response.Headers.Location.OriginalString);
    }

    [Theory]
    [InlineData("/runs", "/runs")]
    [InlineData("/runs/20261203-090000-abcd?x=1", "/runs/20261203-090000-abcd?x=1")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("runs", "/")]
    [InlineData("//andere-seite.example", "/")]
    [InlineData("/\\andere-seite.example", "/")]
    [InlineData("https://andere-seite.example/runs", "/")]
    public void Only_local_addresses_count_as_way_back(string? returnUrl, string expected) =>
        Assert.Equal(expected, LocalUrl.Safe(returnUrl));

    [Fact]
    public async Task An_unknown_account_and_a_wrong_password_get_the_same_message()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var unknown = await client.SignInAsync("niemand@example.ch");
        using var wrong = await client.SignInAsync(Andrea, "ein falsches Passwort");
        var unknownHtml = await unknown.Content.ReadAsStringAsync(Token).Decoded();
        var wrongHtml = await wrong.Content.ReadAsStringAsync(Token).Decoded();

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Contains(SignIn.WrongCombination, unknownHtml, StringComparison.Ordinal);
        Assert.Contains(SignIn.WrongCombination, wrongHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("ein falsches Passwort", wrongHtml, StringComparison.Ordinal);
        Assert.Null(client.SessionCookie);
    }

    [Fact]
    public async Task Five_failed_attempts_lock_the_account_for_15_minutes()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var user = await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        for (var attempt = 1; attempt < AccountStore.MaxFailedAttempts; attempt++)
        {
            using var failed = await client.SignInAsync(Andrea, "ein falsches Passwort");
            Assert.Contains(SignIn.WrongCombination, await failed.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        }

        using var fifth = await client.SignInAsync(Andrea, "ein falsches Passwort");
        using var right = await client.SignInAsync(Andrea);

        Assert.Contains(SignIn.Locked, await fifth.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        Assert.Contains(SignIn.Locked, await right.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        Assert.Null(client.SessionCookie);

        // After the 15 minutes (moved into the past here) the right password works again.
        await AccountTestClient.WithUsersAsync(web, async users =>
        {
            var stored = (await users.FindByIdAsync(user.Id))!;
            var lockoutEnd = await users.GetLockoutEndDateAsync(stored);
            Assert.InRange(lockoutEnd!.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), AccountStore.LockoutTime);
            return await users.SetLockoutEndDateAsync(stored, DateTimeOffset.UtcNow.AddSeconds(-1));
        });
        await client.SignedInAsync(Andrea);
    }

    [Fact]
    public async Task More_than_ten_attempts_a_minute_get_429()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        var fields = AccountTestClient.HiddenFields(await client.PageAsync(AccountStore.SignInPath));
        fields["Input.Email"] = Andrea;
        fields["Input.Password"] = "ein falsches Passwort";

        var statuses = new List<HttpStatusCode>();
        for (var attempt = 0; attempt <= AccountPipeline.AttemptsPerMinute; attempt++)
        {
            using var response = await client.Http.PostAsync(AccountStore.SignInPath, new FormUrlEncodedContent(fields), Token);
            statuses.Add(response.StatusCode);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                Assert.Equal(AccountPipeline.TooManyAttempts, await response.Content.ReadAsStringAsync(Token).Decoded());
            }
        }

        Assert.All(statuses[..AccountPipeline.AttemptsPerMinute], status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync(AccountStore.SignInPath, Token)).StatusCode);
    }

    [Fact]
    public async Task The_session_cookie_is_http_only_same_site_strict_and_ends_with_the_browser()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var response = await client.SignInAsync(Andrea);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith(AccountStore.CookieName + "=", StringComparison.Ordinal));

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sign_out_ends_the_session_on_the_server_also_for_a_copy_of_the_cookie()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);
        var copy = AccountTestClient.WithCookie(web, client.SessionCookie!);
        Assert.Equal(HttpStatusCode.OK, (await copy.GetAsync("/runs", Token)).StatusCode);

        using var response = await client.SignOutAsync();

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(AccountStore.SignInPath, response.Headers.Location?.OriginalString);
        using var afterwards = await copy.GetAsync("/runs", Token);
        Assert.Equal(HttpStatusCode.Redirect, afterwards.StatusCode);
        Assert.Equal(AccountStore.SignInPath, afterwards.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Forms_without_the_antiforgery_token_get_400()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);

        using var signIn = await client.Http.PostAsync(AccountStore.SignInPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "anmelden",
            ["Input.Email"] = Andrea,
            ["Input.Password"] = AccountTestClient.Password,
        }), Token);
        Assert.Equal(HttpStatusCode.BadRequest, signIn.StatusCode);
        Assert.Null(client.SessionCookie);

        await client.SignedInAsync(Andrea);
        using var signOut = await client.Http.PostAsync(AccountPipeline.SignOutPath, new FormUrlEncodedContent([]), Token);
        Assert.Equal(HttpStatusCode.BadRequest, signOut.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/runs", Token)).StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one_and_ends_other_sessions()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);
        var other = AccountTestClient.WithCookie(web, client.SessionCookie!);
        const string next = "ein neues langes Passwort";

        using var wrong = await client.SubmitAsync(AccountPipeline.PasswordPath, PasswordFields("ein falsches Passwort", next));
        var wrongHtml = await wrong.Content.ReadAsStringAsync(Token).Decoded();
        Assert.Contains("Das bisherige Passwort stimmt nicht.", wrongHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(next, wrongHtml, StringComparison.Ordinal);

        using var missing = await client.SubmitAsync(AccountPipeline.PasswordPath, PasswordFields(string.Empty, next));
        Assert.Contains(Password.CurrentMissing, await missing.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);

        using var changed = await client.SubmitAsync(AccountPipeline.PasswordPath, PasswordFields(AccountTestClient.Password, next));
        Assert.Contains("Dein Passwort ist geändert.", await changed.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);

        // This session goes on with a new cookie, the other ends; the old password no longer works.
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/runs", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await other.GetAsync("/runs", Token)).StatusCode);
        var fresh = new AccountTestClient(web);
        Assert.Contains(SignIn.WrongCombination, await (await fresh.SignInAsync(Andrea)).Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        await fresh.SignedInAsync(Andrea, next);
    }

    [Fact]
    public async Task After_a_one_time_password_every_page_leads_to_setting_an_own_password()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea, mustChange: true);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);

        foreach (var path in new[] { "/", "/runs", "/konto", "/runs/20261203-090000-abcd/briefing.md" })
        {
            using var page = await client.Http.GetAsync(path, Token);
            Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
            Assert.Equal(AccountPipeline.PasswordPath, page.Headers.Location?.OriginalString);
        }

        var html = await client.PageAsync(AccountPipeline.PasswordPath);
        Assert.Contains("<title>Passwort festlegen – Weibel</title>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Bisheriges Passwort", html, StringComparison.Ordinal);
        var css = Regex.Match(html, "href=\"(css/app[^\"]*\\.css)\"").Groups[1].Value;
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/" + css, Token)).StatusCode);

        using var same = await client.SubmitAsync(AccountPipeline.PasswordPath, PasswordFields(null, AccountTestClient.Password));
        Assert.Contains("Bitte ein anderes Passwort als das Einmal-Passwort wählen.", await same.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);

        using var set = await client.SubmitAsync(AccountPipeline.PasswordPath, PasswordFields(null, "mein eigenes Passwort"));
        Assert.Equal(HttpStatusCode.Redirect, set.StatusCode);
        Assert.Equal("/", set.Headers.Location?.AbsolutePath);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync("/runs", Token)).StatusCode);
        Assert.False(await AccountTestClient.WithUsersAsync(web, async users => (await users.FindByEmailAsync(Andrea))!.MustChangePassword));
    }

    [Fact]
    public async Task The_header_shows_who_is_signed_in_with_account_and_sign_out()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);

        var html = await client.PageAsync("/");
        var account = await client.PageAsync("/konto");

        Assert.Contains("Angemeldet als </span>andrea@example.ch", html, StringComparison.Ordinal);
        Assert.Contains(">Konto</a>", html, StringComparison.Ordinal);
        Assert.Contains("action=\"konto/abmelden\"", html, StringComparison.Ordinal);
        Assert.Contains("__RequestVerificationToken", html, StringComparison.Ordinal);
        Assert.Contains("<title>Konto – Weibel</title>", account, StringComparison.Ordinal);
        Assert.Contains("andrea@example.ch</dd>", account, StringComparison.Ordinal);
        Assert.Contains("href=\"konto/passwort\"", account, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_accounts_the_header_has_no_account_and_the_account_pages_lead_to_the_start()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);
        var client = new AccountTestClient(web);

        Assert.DoesNotContain("Abmelden", await client.PageAsync("/"), StringComparison.Ordinal);
        foreach (var path in new[] { AccountStore.SignInPath, AccountPipeline.SetupPath, AccountPipeline.PasswordPath, AccountPipeline.AccountPath })
        {
            using var response = await client.Http.GetAsync(path, Token);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/", response.Headers.Location?.AbsolutePath);
        }
    }

    [Fact]
    public async Task The_account_pages_keep_to_the_glossary()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);
        Assert.Empty(Blocklist.Words(await client.PageAsync(AccountPipeline.SetupPath)));

        await AccountTestClient.CreateAccountAsync(web, Andrea);
        Assert.Empty(Blocklist.Words(await client.PageAsync(AccountStore.SignInPath)));
        Assert.Empty(Blocklist.Words(await (await client.SignInAsync(Andrea, "ein falsches Passwort")).Content.ReadAsStringAsync(Token).Decoded()));
        await client.SignedInAsync(Andrea);
        Assert.Empty(Blocklist.Words(await client.PageAsync(AccountPipeline.PasswordPath)));
        Assert.Empty(Blocklist.Words(await client.PageAsync(AccountPipeline.AccountPath)));
    }

    /// <summary>Without <paramref name="current"/> as on «Passwort festlegen», which has no field for it.</summary>
    private static Dictionary<string, string> PasswordFields(string? current, string next)
    {
        var fields = new Dictionary<string, string> { ["Input.Next"] = next, ["Input.Repeat"] = next };
        if (current is not null)
        {
            fields["Input.Current"] = current;
        }

        return fields;
    }
}

/// <summary>Spans of the accounts (AK-9.4): alone, so that no other test adds spans.</summary>
[Collection(nameof(ActivityTests))]
public class AccountSpanTests
{
    [Fact]
    public async Task Sign_in_failure_lockout_and_sign_out_are_spans_with_a_pseudonym_and_no_address_or_password()
    {
        using var recorder = new ActivityRecorder(AccountTelemetry.SourceName);
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var client = new AccountTestClient(web);
        using (await client.SubmitAsync(AccountPipeline.SetupPath, new Dictionary<string, string>
        {
            ["Input.Email"] = "andrea@example.ch",
            ["Input.Password"] = AccountTestClient.Password,
            ["Input.Repeat"] = AccountTestClient.Password,
            ["Input.Code"] = web.Services.GetRequiredService<SetupCode>().Current!,
        }))
        {
        }

        using (await client.SignOutAsync())
        {
        }

        using (await client.SignInAsync("niemand@example.ch"))
        {
        }

        for (var attempt = 0; attempt < AccountStore.MaxFailedAttempts; attempt++)
        {
            using (await client.SignInAsync("andrea@example.ch", "ein falsches Passwort"))
            {
            }
        }

        var user = await AccountTestClient.WithUsersAsync(web, users => users.FindByEmailAsync("andrea@example.ch"));
        var pseudonym = AccountTelemetry.Pseudonym(user!.Id);
        var spans = recorder.Completed;

        Assert.Equal(
            [AccountTelemetry.Setup, AccountTelemetry.SignIn, AccountTelemetry.SignOut, AccountTelemetry.SignInFailed, AccountTelemetry.SignInFailed, AccountTelemetry.SignInFailed, AccountTelemetry.SignInFailed, AccountTelemetry.SignInFailed, AccountTelemetry.LockedOut],
            spans.Select(span => span.OperationName));
        Assert.Null(spans[3].GetTagItem(AccountTelemetry.AccountTag));
        Assert.All(spans.Where((_, index) => index != 3), span => Assert.Equal(pseudonym, span.GetTagItem(AccountTelemetry.AccountTag)));
        Assert.DoesNotContain(user.Id, pseudonym, StringComparison.Ordinal);
        Assert.All(spans.SelectMany(span => span.TagObjects), tag =>
        {
            Assert.DoesNotContain("@", tag.Value?.ToString() ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("Passwort", tag.Value?.ToString() ?? string.Empty, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Switching_two_factor_on_and_off_and_new_codes_are_spans_without_key_or_codes()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        using var recorder = new ActivityRecorder(AccountTelemetry.SourceName);
        var (client, key, codes) = await TwoFactorTests.SwitchedOnAsync(web);
        Assert.NotEmpty(codes);
        using (await client.SubmitFormAsync(AccountPipeline.TwoFactorPath, "neue-codes", new Dictionary<string, string> { ["Renew.Code"] = Totp.Code(key) }))
        {
        }

        using (await client.SubmitFormAsync(AccountPipeline.TwoFactorPath, "ausschalten", new Dictionary<string, string> { ["Disable.Code"] = Totp.Code(key) }))
        {
        }

        var user = await AccountTestClient.WithUsersAsync(web, users => users.FindByEmailAsync("andrea@example.ch"));
        var spans = recorder.Completed.Where(span => span.OperationName != AccountTelemetry.SignIn).ToList();

        Assert.Equal([AccountTelemetry.TwoFactorEnabled, AccountTelemetry.RecoveryCodes, AccountTelemetry.TwoFactorDisabled], spans.Select(span => span.OperationName));
        Assert.All(spans, span =>
        {
            Assert.Equal(AccountTelemetry.Pseudonym(user!.Id), span.GetTagItem(AccountTelemetry.AccountTag));
            Assert.All(span.TagObjects, tag =>
            {
                var value = tag.Value?.ToString() ?? string.Empty;
                Assert.DoesNotContain(key, value, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("@", value, StringComparison.Ordinal);
            });
        });
    }

    [Fact]
    public async Task Actions_of_the_administration_are_spans_with_pseudonyms_of_account_and_administrator()
    {
        await using var fixture = new RunFixture();
        await using var web = AccountTestClient.Accounts(fixture);
        var administrator = await AccountTestClient.CreateAccountAsync(web, "admin@example.ch", admin: true);
        var actor = await AccountAdminTests.PrincipalAsync(web, administrator);
        var admin = web.Services.GetRequiredService<AccountAdmin>();
        using var recorder = new ActivityRecorder(AccountTelemetry.SourceName);

        var created = await admin.CreateAsync(actor, "andrea@example.ch", administrator: false);
        var andrea = (await AccountTestClient.WithUsersAsync(web, users => users.FindByEmailAsync("andrea@example.ch")))!;
        await admin.LockAsync(actor, andrea.Id);
        await admin.UnlockAsync(actor, andrea.Id);
        await admin.SetRoleAsync(actor, andrea.Id, administrator: true);
        await admin.NewOneTimePasswordAsync(actor, andrea.Id);
        await admin.ResetTwoFactorAsync(actor, andrea.Id);
        await admin.DeleteAsync(actor, andrea.Id);
        var spans = recorder.Completed;

        Assert.Equal(
            [AccountTelemetry.Created, AccountTelemetry.Locked, AccountTelemetry.Unlocked, AccountTelemetry.RoleChanged, AccountTelemetry.OneTimePassword, AccountTelemetry.TwoFactorReset, AccountTelemetry.Deleted],
            spans.Select(span => span.OperationName));
        Assert.All(spans, span =>
        {
            Assert.Equal(AccountTelemetry.Pseudonym(andrea.Id), span.GetTagItem(AccountTelemetry.AccountTag));
            Assert.Equal(AccountTelemetry.Pseudonym(administrator.Id), span.GetTagItem(AccountTelemetry.ActorTag));
            Assert.All(span.TagObjects, tag =>
            {
                Assert.DoesNotContain("@", tag.Value?.ToString() ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(created.OneTimePassword!, tag.Value?.ToString() ?? string.Empty, StringComparison.Ordinal);
            });
        });
    }
}
