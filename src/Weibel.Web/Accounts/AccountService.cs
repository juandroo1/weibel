using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Weibel.Web.Accounts;

/// <summary>Result of a sign-in: one message for every wrong combination, its own for a locked account (AK-1.2).</summary>
public enum SignInOutcome
{
    Success,
    Failed,
    LockedOut,
}

/// <summary>Result of the first setup.</summary>
public enum SetupOutcome
{
    Success,
    WrongCode,
    AlreadyDone,
    Invalid,
}

/// <summary>
/// Sign-in, setup, password and sign-out of the mode accounts (spec 004, task 0.3), with their spans. Only on static
/// pages and endpoints: identity sets cookies only outside the interactive connection.
/// </summary>
public sealed class AccountService(
    UserManager<WeibelUser> users,
    SignInManager<WeibelUser> signIn,
    WeibelDbContext database,
    SetupCode setupCode,
    TimeProvider time)
{
    public Task<bool> AnyAccountAsync(CancellationToken cancellationToken = default) => users.Users.AnyAsync(cancellationToken);

    public async Task<SignInOutcome> SignInAsync(string email, string password)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            AccountTelemetry.Record(AccountTelemetry.SignInFailed, null);
            return SignInOutcome.Failed;
        }

        var result = await signIn.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            user.LastSignInAt = time.GetUtcNow();
            await users.UpdateAsync(user);
            AccountTelemetry.Record(AccountTelemetry.SignIn, user);
            return SignInOutcome.Success;
        }

        if (result.IsLockedOut)
        {
            AccountTelemetry.Record(AccountTelemetry.LockedOut, user);
            return SignInOutcome.LockedOut;
        }

        AccountTelemetry.Record(AccountTelemetry.SignInFailed, user);
        return SignInOutcome.Failed;
    }

    /// <summary>
    /// The first account, with the role administrator, and signs it in (AK-1.4). One at a time; the second of two
    /// simultaneous requests finds the account of the first.
    /// </summary>
    public async Task<(SetupOutcome Outcome, IReadOnlyList<IdentityError> Errors)> SetupAsync(string email, string password, string? code)
    {
        await setupCode.Setup.WaitAsync();
        try
        {
            if (await users.Users.AnyAsync())
            {
                return (SetupOutcome.AlreadyDone, []);
            }

            if (!setupCode.Matches(code))
            {
                return (SetupOutcome.WrongCode, []);
            }

            email = email.Trim();
            var user = new WeibelUser { UserName = email, Email = email, CreatedAt = time.GetUtcNow() };
            await using (var transaction = await database.Database.BeginTransactionAsync())
            {
                var created = await users.CreateAsync(user, password);
                if (!created.Succeeded)
                {
                    return (SetupOutcome.Invalid, [.. created.Errors]);
                }

                var role = await users.AddToRoleAsync(user, WeibelRoles.Administrator);
                if (!role.Succeeded)
                {
                    return (SetupOutcome.Invalid, [.. role.Errors]);
                }

                await transaction.CommitAsync();
            }

            setupCode.Clear();
            AccountTelemetry.Record(AccountTelemetry.Setup, user);
            await signIn.SignInAsync(user, isPersistent: false);
            user.LastSignInAt = time.GetUtcNow();
            await users.UpdateAsync(user);
            AccountTelemetry.Record(AccountTelemetry.SignIn, user);
            return (SetupOutcome.Success, []);
        }
        finally
        {
            setupCode.Setup.Release();
        }
    }

    /// <summary>Whether the signed-in person must set a password first (after a one-time password, AK-2.4).</summary>
    public async Task<bool> MustChangePasswordAsync(ClaimsPrincipal principal) =>
        await users.GetUserAsync(principal) is { MustChangePassword: true };

    /// <summary>Changes the password with the current one (AK-1.5); a new session, the others end.</summary>
    public async Task<IdentityResult> ChangePasswordAsync(ClaimsPrincipal principal, string current, string next)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return IdentityResult.Failed(users.ErrorDescriber.DefaultError());
        }

        var result = await users.ChangePasswordAsync(user, current, next);
        if (result.Succeeded)
        {
            await signIn.RefreshSignInAsync(user);
            AccountTelemetry.Record(AccountTelemetry.PasswordChanged, user);
        }

        return result;
    }

    /// <summary>Sets the own password after a one-time password, without asking for it again (decision log, task 0.3).</summary>
    public async Task<IdentityResult> SetPasswordAsync(ClaimsPrincipal principal, string next)
    {
        var user = await users.GetUserAsync(principal);
        if (user is not { MustChangePassword: true })
        {
            return IdentityResult.Failed(users.ErrorDescriber.DefaultError());
        }

        if (await users.CheckPasswordAsync(user, next))
        {
            return IdentityResult.Failed(new IdentityError { Code = "SameAsOneTime", Description = "Bitte ein anderes Passwort als das Einmal-Passwort wählen." });
        }

        var result = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), next);
        if (!result.Succeeded)
        {
            return result;
        }

        user.MustChangePassword = false;
        result = await users.UpdateAsync(user);
        if (result.Succeeded)
        {
            await signIn.RefreshSignInAsync(user);
            AccountTelemetry.Record(AccountTelemetry.PasswordChanged, user);
        }

        return result;
    }

    /// <summary>
    /// Ends the session on the server (AK-1.3): a new security stamp makes every copy of the cookie invalid, on all
    /// devices. Running briefings go on.
    /// </summary>
    public async Task SignOutAsync(ClaimsPrincipal principal)
    {
        var user = await users.GetUserAsync(principal);
        if (user is not null)
        {
            await users.UpdateSecurityStampAsync(user);
            AccountTelemetry.Record(AccountTelemetry.SignOut, user);
        }

        await signIn.SignOutAsync();
    }
}
