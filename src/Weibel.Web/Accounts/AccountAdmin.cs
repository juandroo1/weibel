using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Weibel.Web.Accounts;

/// <summary>State of an account in the administration (AK-2.1).</summary>
public enum AccountState
{
    Active,

    /// <summary>Locked by an administrator, until unlocked.</summary>
    Locked,

    /// <summary>Locked for 15 minutes after five failed attempts (AK-1.2).</summary>
    LockedForNow,
}

/// <summary>
/// An account in the list of the administration: no briefings, keys or costs (AK-2.1).
/// </summary>
public sealed record AccountRow(
    string Id,
    string Email,
    bool IsAdministrator,
    AccountState State,
    DateTimeOffset? LockedUntil,
    bool HasApiKey,
    DateTimeOffset? LastSignInAt,
    bool IsSelf,
    bool IsLastAdministrator,
    bool TwoFactor);

/// <summary>Result of an action of the administration; with the one-time password if one was created.</summary>
/// <param name="Note">Something the administrator should know after a success, e.g. briefings that stayed.</param>
public sealed record AdminResult(bool Succeeded, string? Error = null, string? OneTimePassword = null, string? Note = null)
{
    public static AdminResult Ok(string? oneTimePassword = null) => new(true, OneTimePassword: oneTimePassword);

    public static AdminResult Failed(string error) => new(false, error);
}

/// <summary>
/// The administration of accounts (spec 004, task 0.4; AK-2.1 to AK-2.7). Every action checks in the database that
/// the acting person is an administrator and not locked, runs in its own scope (the interactive connection would
/// otherwise keep stale data) and, one at a time, so that two administrators cannot remove the last one together.
/// </summary>
/// <param name="runs">Cancels the briefings in work of a locked account (AK-2.3).</param>
public sealed class AccountAdmin(IServiceScopeFactory scopes, TimeProvider time, Weibel.Web.Runs.RunCoordinator? runs = null)
{
    public const string NotAllowed = "Nur Administratoren können Konten verwalten.";
    public const string Gone = "Dieses Konto gibt es nicht mehr.";
    public const string Self = "Dein eigenes Konto änderst du unter «Konto».";
    public const string LastAdministrator = "Letzter Administrator: lässt sich nicht sperren, löschen oder zum Benutzer machen.";

    /// <summary>A lock by an administrator: until unlocked.</summary>
    public static readonly DateTimeOffset LockedForever = DateTimeOffset.MaxValue;

    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>All accounts by e-mail address; null if the acting person is no administrator.</summary>
    public async Task<IReadOnlyList<AccountRow>?> ListAsync(ClaimsPrincipal actor)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = Users(scope);
        var acting = await ActingAdministratorAsync(users, actor);
        if (acting is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        var inRole = await users.GetUsersInRoleAsync(WeibelRoles.Administrator);
        var administrators = inRole.Select(user => user.Id).ToHashSet(StringComparer.Ordinal);
        var activeAdministrators = inRole.Count(user => !IsLockedByAdministrator(user));
        var all = await users.Users.OrderBy(user => user.Email).ToListAsync();
        return [.. all.Select(user =>
        {
            var isAdministrator = administrators.Contains(user.Id);
            return new AccountRow(
                user.Id,
                user.Email ?? user.UserName ?? string.Empty,
                isAdministrator,
                StateOf(user, now),
                user.LockoutEnd is { } end && end > now && end != LockedForever ? end : null,
                user.ApiKeyProtected is not null,
                user.LastSignInAt,
                user.Id == acting.Id,
                isAdministrator && !IsLockedByAdministrator(user) && activeAdministrators == 1,
                user.TwoFactorEnabled);
        })];
    }

    /// <summary>A new account with a one-time password, shown once (AK-2.2).</summary>
    public Task<AdminResult> CreateAsync(ClaimsPrincipal actor, string email, bool administrator) =>
        AsAdministratorAsync(actor, async (users, database, acting) =>
        {
            email = email.Trim();
            var password = OneTimePassword.Create();
            var user = new WeibelUser { UserName = email, Email = email, CreatedAt = time.GetUtcNow(), MustChangePassword = true };
            await using var transaction = await database.Database.BeginTransactionAsync();
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                return AdminResult.Failed(created.Errors.First().Description);
            }

            var role = await users.AddToRoleAsync(user, administrator ? WeibelRoles.Administrator : WeibelRoles.User);
            if (!role.Succeeded)
            {
                return AdminResult.Failed(role.Errors.First().Description);
            }

            await transaction.CommitAsync();
            AccountTelemetry.Record(AccountTelemetry.Created, user.Id, acting.Id);
            return AdminResult.Ok(password);
        });

    /// <summary>Locks the account until unlocked; its sessions end at the next page and its briefings in work are cancelled (AK-2.3).</summary>
    public Task<AdminResult> LockAsync(ClaimsPrincipal actor, string accountId) =>
        OnOtherAccountAsync(actor, accountId, protectLastAdministrator: true, async (users, acting, target) =>
        {
            await users.SetLockoutEnabledAsync(target, true);
            await users.SetLockoutEndDateAsync(target, LockedForever);
            await users.UpdateSecurityStampAsync(target);
            runs?.CancelOwnedBy(target.Id);
            AccountTelemetry.Record(AccountTelemetry.Locked, target.Id, acting.Id);
            return AdminResult.Ok();
        });

    /// <summary>Unlocks, also after failed attempts.</summary>
    public Task<AdminResult> UnlockAsync(ClaimsPrincipal actor, string accountId) =>
        OnOtherAccountAsync(actor, accountId, protectLastAdministrator: false, async (users, acting, target) =>
        {
            await users.SetLockoutEndDateAsync(target, null);
            await users.ResetAccessFailedCountAsync(target);
            AccountTelemetry.Record(AccountTelemetry.Unlocked, target.Id, acting.Id);
            return AdminResult.Ok();
        });

    /// <summary>Administrator or user; the new role holds from the next page on (AK-2.6 for the last administrator).</summary>
    public Task<AdminResult> SetRoleAsync(ClaimsPrincipal actor, string accountId, bool administrator) =>
        OnOtherAccountAsync(actor, accountId, protectLastAdministrator: !administrator, async (users, acting, target) =>
        {
            var (remove, add) = administrator ? (WeibelRoles.User, WeibelRoles.Administrator) : (WeibelRoles.Administrator, WeibelRoles.User);
            if (await users.IsInRoleAsync(target, remove))
            {
                await users.RemoveFromRoleAsync(target, remove);
            }

            if (!await users.IsInRoleAsync(target, add))
            {
                await users.AddToRoleAsync(target, add);
            }

            await users.UpdateSecurityStampAsync(target);
            AccountTelemetry.Record(AccountTelemetry.RoleChanged, target.Id, acting.Id);
            return AdminResult.Ok();
        });

    /// <summary>
    /// A new one-time password after a forgotten password (AK-2.4): the old one stops working, sessions end, a lock
    /// after failed attempts ends too; a lock by an administrator stays.
    /// </summary>
    public Task<AdminResult> NewOneTimePasswordAsync(ClaimsPrincipal actor, string accountId) =>
        OnOtherAccountAsync(actor, accountId, protectLastAdministrator: false, async (users, acting, target) =>
        {
            var password = OneTimePassword.Create();
            var reset = await users.ResetPasswordAsync(target, await users.GeneratePasswordResetTokenAsync(target), password);
            if (!reset.Succeeded)
            {
                return AdminResult.Failed(reset.Errors.First().Description);
            }

            target.MustChangePassword = true;
            target.AccessFailedCount = 0;
            if (!IsLockedByAdministrator(target))
            {
                target.LockoutEnd = null;
            }

            await users.UpdateAsync(target);
            AccountTelemetry.Record(AccountTelemetry.OneTimePassword, target.Id, acting.Id);
            return AdminResult.Ok(password);
        });

    /// <summary>
    /// Resets the two-factor sign-in (AK-8.5, phone lost): off, without key and recovery codes; the person signs in
    /// with the password alone and can set it up again. Its sessions end.
    /// </summary>
    public Task<AdminResult> ResetTwoFactorAsync(ClaimsPrincipal actor, string accountId) =>
        OnOtherAccountAsync(actor, accountId, protectLastAdministrator: false, async (users, acting, target) =>
        {
            await AccountService.SwitchOffAsync(users, target);
            AccountTelemetry.Record(AccountTelemetry.TwoFactorReset, target.Id, acting.Id);
            return AdminResult.Ok();
        });

    /// <summary>Deletes the account with its key (AK-2.5); its briefings follow with task 1.4.</summary>
    public Task<AdminResult> DeleteAsync(ClaimsPrincipal actor, string accountId) =>
        OnOtherAccountAsync(actor, accountId, protectLastAdministrator: true, async (users, acting, target) =>
        {
            var deleted = await users.DeleteAsync(target);
            if (!deleted.Succeeded)
            {
                return AdminResult.Failed(deleted.Errors.First().Description);
            }

            // Its briefings go with it (AK-2.5); those in work are cancelled first.
            var kept = runs is null ? 0 : await runs.DeleteOwnedAsync(target.Id);
            AccountTelemetry.Record(AccountTelemetry.Deleted, target.Id, acting.Id);
            return kept == 0 ? AdminResult.Ok() : AdminResult.Ok() with { Note = KeptBriefings(kept) };
        });

    public static bool IsLockedByAdministrator(WeibelUser user) => user.LockoutEnd == LockedForever;

    public static string KeptBriefings(int count) => count == 1
        ? "1 Briefing konnte nicht gelöscht werden, weil es gerade an anderer Stelle bearbeitet wird; es ist für niemanden mehr sichtbar."
        : $"{count} Briefings konnten nicht gelöscht werden, weil sie gerade an anderer Stelle bearbeitet werden; sie sind für niemanden mehr sichtbar.";

    private static AccountState StateOf(WeibelUser user, DateTimeOffset now) =>
        IsLockedByAdministrator(user) ? AccountState.Locked
        : user.LockoutEnd is { } end && end > now ? AccountState.LockedForNow
        : AccountState.Active;

    private static UserManager<WeibelUser> Users(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();

    private async Task<WeibelUser?> ActingAdministratorAsync(UserManager<WeibelUser> users, ClaimsPrincipal actor)
    {
        var acting = await users.GetUserAsync(actor);
        return acting is not null
            && !(acting.LockoutEnd is { } end && end > time.GetUtcNow())
            && await users.IsInRoleAsync(acting, WeibelRoles.Administrator)
            ? acting
            : null;
    }

    private async Task<AdminResult> AsAdministratorAsync(ClaimsPrincipal actor, Func<UserManager<WeibelUser>, WeibelDbContext, WeibelUser, Task<AdminResult>> action)
    {
        await gate.WaitAsync();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var users = Users(scope);
            var acting = await ActingAdministratorAsync(users, actor);
            return acting is null
                ? AdminResult.Failed(NotAllowed)
                : await action(users, scope.ServiceProvider.GetRequiredService<WeibelDbContext>(), acting);
        }
        finally
        {
            gate.Release();
        }
    }

    private Task<AdminResult> OnOtherAccountAsync(
        ClaimsPrincipal actor,
        string accountId,
        bool protectLastAdministrator,
        Func<UserManager<WeibelUser>, WeibelUser, WeibelUser, Task<AdminResult>> action) =>
        AsAdministratorAsync(actor, async (users, _, acting) =>
        {
            var target = await users.FindByIdAsync(accountId);
            if (target is null)
            {
                return AdminResult.Failed(Gone);
            }

            if (target.Id == acting.Id)
            {
                return AdminResult.Failed(Self);
            }

            if (protectLastAdministrator
                && await users.IsInRoleAsync(target, WeibelRoles.Administrator)
                && !IsLockedByAdministrator(target)
                && (await users.GetUsersInRoleAsync(WeibelRoles.Administrator)).Count(user => !IsLockedByAdministrator(user)) <= 1)
            {
                return AdminResult.Failed(LastAdministrator);
            }

            return await action(users, acting, target);
        });
}
