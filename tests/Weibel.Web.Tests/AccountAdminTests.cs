using System.Net;
using System.Security.Claims;

using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;

namespace Weibel.Web.Tests;

/// <summary>The administration of accounts (spec 004, task 0.4; AK-2.1 to AK-2.7), against SQLite, without cost.</summary>
public partial class AccountAdminTests
{
    private const string Admin = "admin@example.ch";
    private const string Andrea = "andrea@example.ch";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    internal static async Task<ClaimsPrincipal> PrincipalAsync(WebFactory web, WeibelUser user)
    {
        await using var scope = web.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
        return await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<WeibelUser>>().CreateAsync((await users.FindByIdAsync(user.Id))!);
    }

    private static async Task<(WebFactory Web, AccountAdmin Admin, ClaimsPrincipal Actor, WeibelUser Administrator)> StartAsync(RunFixture fixture)
    {
        var web = AccountTestClient.Accounts(fixture);
        var administrator = await AccountTestClient.CreateAccountAsync(web, Admin, admin: true);
        return (web, web.Services.GetRequiredService<AccountAdmin>(), await PrincipalAsync(web, administrator), administrator);
    }

    private static Task<WeibelUser?> FindAsync(WebFactory web, string email) => AccountTestClient.WithUsersAsync(web, users => users.FindByEmailAsync(email));

    [GeneratedRegex("^[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{4}(-[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{4}){4}$")]
    private static partial Regex OneTimeFormat();

    [Fact]
    public async Task A_new_account_gets_a_one_time_password_that_leads_to_setting_an_own_one()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;

        var result = await admin.CreateAsync(actor, " " + Andrea + " ", administrator: false);

        Assert.True(result.Succeeded);
        Assert.Matches(OneTimeFormat(), result.OneTimePassword);
        var user = (await FindAsync(web, Andrea))!;
        Assert.True(user.MustChangePassword);
        Assert.DoesNotContain(result.OneTimePassword!, user.PasswordHash, StringComparison.Ordinal);
        Assert.True(await AccountTestClient.WithUsersAsync(web, users => users.IsInRoleAsync(user, WeibelRoles.User)));

        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea, result.OneTimePassword!);
        using var start = await client.Http.GetAsync("/", Token);
        Assert.Equal(AccountPipeline.PasswordPath, start.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task An_address_with_an_account_gets_no_second_one()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        Assert.True((await admin.CreateAsync(actor, Andrea, administrator: false)).Succeeded);

        var again = await admin.CreateAsync(actor, Andrea.ToUpperInvariant(), administrator: true);

        Assert.False(again.Succeeded);
        Assert.Equal("Für diese E-Mail-Adresse gibt es schon ein Konto.", again.Error);
        Assert.Null(again.OneTimePassword);
    }

    [Fact]
    public async Task A_locked_account_cannot_sign_in_and_its_session_ends_at_the_next_page()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);

        Assert.True((await admin.LockAsync(actor, andrea.Id)).Succeeded);

        using var page = await client.Http.GetAsync("/runs", Token);
        Assert.Equal(AccountStore.SignInPath, page.Headers.Location?.AbsolutePath);
        using var signIn = await new AccountTestClient(web).SignInAsync(Andrea);
        Assert.Contains(SignIn.Locked, await signIn.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        Assert.Equal(AccountState.Locked, (await admin.ListAsync(actor))!.Single(row => row.Email == Andrea).State);
        Assert.False(await AccountTestClient.WithUsersAsync(web, async users => await RevalidatingAccountState.IsValidAsync(
            users, await PrincipalAsync(web, andrea), new IdentityOptions())));

        Assert.True((await admin.UnlockAsync(actor, andrea.Id)).Succeeded);
        await new AccountTestClient(web).SignedInAsync(Andrea);
    }

    [Fact]
    public async Task Unlocking_also_ends_a_lock_after_failed_attempts()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        for (var attempt = 0; attempt < AccountStore.MaxFailedAttempts; attempt++)
        {
            using var _ = await client.SignInAsync(Andrea, "ein falsches Passwort");
        }

        var row = (await admin.ListAsync(actor))!.Single(row => row.Email == Andrea);
        Assert.Equal(AccountState.LockedForNow, row.State);
        Assert.NotNull(row.LockedUntil);

        Assert.True((await admin.UnlockAsync(actor, andrea.Id)).Succeeded);
        await client.SignedInAsync(Andrea);
    }

    [Fact]
    public async Task A_new_one_time_password_replaces_the_old_password_and_ends_sessions()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);

        var result = await admin.NewOneTimePasswordAsync(actor, andrea.Id);

        Assert.True(result.Succeeded);
        Assert.Matches(OneTimeFormat(), result.OneTimePassword);
        Assert.Equal(HttpStatusCode.Redirect, (await client.Http.GetAsync("/runs", Token)).StatusCode);
        var fresh = new AccountTestClient(web);
        Assert.Contains(SignIn.WrongCombination, await (await fresh.SignInAsync(Andrea)).Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
        await fresh.SignedInAsync(Andrea, result.OneTimePassword!);
        Assert.True((await FindAsync(web, Andrea))!.MustChangePassword);
    }

    [Fact]
    public async Task A_new_one_time_password_keeps_a_lock_by_an_administrator()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        await admin.LockAsync(actor, andrea.Id);

        var result = await admin.NewOneTimePasswordAsync(actor, andrea.Id);

        using var signIn = await new AccountTestClient(web).SignInAsync(Andrea, result.OneTimePassword!);
        Assert.Contains(SignIn.Locked, await signIn.Content.ReadAsStringAsync(Token).Decoded(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_role_changes_from_the_next_page_on()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        var client = new AccountTestClient(web);
        await client.SignedInAsync(Andrea);
        Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync(AdministrationPath, Token)).StatusCode);

        Assert.True((await admin.SetRoleAsync(actor, andrea.Id, administrator: true)).Succeeded);
        await client.SignedInAsync(Andrea);
        Assert.Equal(HttpStatusCode.OK, (await client.Http.GetAsync(AdministrationPath, Token)).StatusCode);

        Assert.True((await admin.SetRoleAsync(actor, andrea.Id, administrator: false)).Succeeded);
        Assert.True(await AccountTestClient.WithUsersAsync(web, async users => await users.IsInRoleAsync((await users.FindByIdAsync(andrea.Id))!, WeibelRoles.User)));
        Assert.False(await AccountTestClient.WithUsersAsync(web, async users => await users.IsInRoleAsync((await users.FindByIdAsync(andrea.Id))!, WeibelRoles.Administrator)));
    }

    [Fact]
    public async Task A_deleted_account_is_gone_with_its_key()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        await AccountTestClient.WithUsersAsync(web, async users =>
        {
            var stored = (await users.FindByIdAsync(andrea.Id))!;
            stored.ApiKeyProtected = "verschluesselt";
            stored.ApiKeyHint = "abcd";
            return await users.UpdateAsync(stored);
        });
        Assert.True((await admin.ListAsync(actor))!.Single(row => row.Email == Andrea).HasApiKey);

        Assert.True((await admin.DeleteAsync(actor, andrea.Id)).Succeeded);

        Assert.Null(await FindAsync(web, Andrea));
        Assert.Equal(AccountAdmin.Gone, (await admin.LockAsync(actor, andrea.Id)).Error);
    }

    [Fact]
    public async Task The_own_account_cannot_be_locked_deleted_made_a_user_or_reset()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, administrator) = await StartAsync(fixture);
        await using var _web = web;

        Assert.Equal(AccountAdmin.Self, (await admin.LockAsync(actor, administrator.Id)).Error);
        Assert.Equal(AccountAdmin.Self, (await admin.DeleteAsync(actor, administrator.Id)).Error);
        Assert.Equal(AccountAdmin.Self, (await admin.SetRoleAsync(actor, administrator.Id, administrator: false)).Error);
        Assert.Equal(AccountAdmin.Self, (await admin.NewOneTimePasswordAsync(actor, administrator.Id)).Error);
        var row = (await admin.ListAsync(actor))!.Single();
        Assert.True(row.IsSelf);
        Assert.True(row.IsLastAdministrator);
    }

    [Fact]
    public async Task The_last_active_administrator_stays_because_no_one_else_may_act()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, administrator) = await StartAsync(fixture);
        await using var _web = web;
        var second = await AccountTestClient.CreateAccountAsync(web, "zweite@example.ch", admin: true);
        var secondActor = await PrincipalAsync(web, second);
        var user = await AccountTestClient.CreateAccountAsync(web, Andrea);
        var userActor = await PrincipalAsync(web, user);

        // Two administrators lock each other at the same time: only one of them succeeds (AK-2.6).
        var results = await Task.WhenAll(admin.LockAsync(actor, second.Id), admin.LockAsync(secondActor, administrator.Id));
        Assert.Single(results, result => result.Succeeded);
        Assert.Single(results, result => result.Error == AccountAdmin.NotAllowed);

        var (last, locked) = results[0].Succeeded ? (administrator, second) : (second, administrator);
        var lockedActor = await PrincipalAsync(web, locked);
        foreach (var attempt in new Func<ClaimsPrincipal, Task<AdminResult>>[]
        {
            by => admin.LockAsync(by, last.Id),
            by => admin.DeleteAsync(by, last.Id),
            by => admin.SetRoleAsync(by, last.Id, administrator: false),
        })
        {
            Assert.Equal(AccountAdmin.NotAllowed, (await attempt(lockedActor)).Error);
            Assert.Equal(AccountAdmin.NotAllowed, (await attempt(userActor)).Error);
        }

        Assert.Null(await admin.ListAsync(userActor));
        Assert.True((await admin.ListAsync(await PrincipalAsync(web, last)))!.Single(row => row.Id == last.Id).IsLastAdministrator);
    }

    [Fact]
    public async Task A_person_who_lost_the_role_can_no_longer_act_even_with_an_old_principal()
    {
        await using var fixture = new RunFixture();
        var (web, admin, actor, _) = await StartAsync(fixture);
        await using var _web = web;
        var second = await AccountTestClient.CreateAccountAsync(web, "zweite@example.ch", admin: true);
        var oldPrincipal = await PrincipalAsync(web, second);

        Assert.True((await admin.SetRoleAsync(actor, second.Id, administrator: false)).Succeeded);

        Assert.True(oldPrincipal.IsInRole(WeibelRoles.Administrator));
        Assert.Equal(AccountAdmin.NotAllowed, (await admin.CreateAsync(oldPrincipal, Andrea, administrator: true)).Error);
        Assert.Null(await FindAsync(web, Andrea));
    }

    private const string AdministrationPath = "/verwaltung";
}
