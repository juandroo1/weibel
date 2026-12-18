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

    /// <summary>The password is right; a code of the authenticator app follows (AK-8.3).</summary>
    TwoFactor,

    /// <summary>A code without the password before it (or after its five minutes).</summary>
    NoPassword,
}

/// <summary>State of the two-factor sign-in of an account (AK-8.1 to AK-8.4).</summary>
public sealed record TwoFactorState(bool Enabled, int RecoveryCodesLeft);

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
    /// <summary>Recovery codes per two-factor sign-in (AK-8.2).</summary>
    public const int RecoveryCodeCount = 10;

    /// <summary>Where identity keeps the key of the authenticator app.</summary>
    private const string AuthenticatorKeyProvider = "[AspNetUserStore]";
    private const string AuthenticatorKeyName = "AuthenticatorKey";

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

        if (result.RequiresTwoFactor)
        {
            return SignInOutcome.TwoFactor;
        }

        return Failed(result, user);
    }

    /// <summary>Whether a password was accepted a moment ago and a code is expected.</summary>
    public async Task<bool> AwaitsCodeAsync() => await signIn.GetTwoFactorAuthenticationUserAsync() is not null;

    /// <summary>
    /// The second step (AK-8.3): a code of the app or a recovery code, which then is used up. Wrong codes count
    /// towards the lockout of AK-1.2.
    /// </summary>
    public async Task<SignInOutcome> SignInWithCodeAsync(string code, bool recovery)
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            return SignInOutcome.NoPassword;
        }

        var result = recovery
            ? await signIn.TwoFactorRecoveryCodeSignInAsync(RecoveryCode(code))
            : await signIn.TwoFactorAuthenticatorSignInAsync(AppCode(code), isPersistent: false, rememberClient: false);
        if (result.Succeeded)
        {
            user = (await users.FindByIdAsync(user.Id))!;
            user.LastSignInAt = time.GetUtcNow();
            await users.UpdateAsync(user);
            AccountTelemetry.Record(AccountTelemetry.SignIn, user);
            return SignInOutcome.Success;
        }

        return Failed(result, user);
    }

    public async Task<TwoFactorState> TwoFactorAsync(ClaimsPrincipal principal)
    {
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        return new TwoFactorState(await users.GetTwoFactorEnabledAsync(user), await users.CountRecoveryCodesAsync(user));
    }

    /// <summary>A new key for the app (AK-8.1); the session gets a new cookie, as the security stamp changes.</summary>
    public async Task<string> StartTwoFactorAsync(ClaimsPrincipal principal)
    {
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        await users.ResetAuthenticatorKeyAsync(user);
        await signIn.RefreshSignInAsync(user);
        return (await users.GetAuthenticatorKeyAsync(user))!;
    }

    /// <summary>The key of the app that waits for its first code; null without one.</summary>
    public async Task<string?> PendingKeyAsync(ClaimsPrincipal principal) =>
        await users.GetUserAsync(principal) is { } user && !await users.GetTwoFactorEnabledAsync(user)
            ? await users.GetAuthenticatorKeyAsync(user)
            : null;

    /// <summary>
    /// Switched on only with a code of the app (AK-8.1); returns the 10 recovery codes, shown once (AK-8.2), or null
    /// for a wrong code.
    /// </summary>
    public async Task<IReadOnlyList<string>?> ConfirmTwoFactorAsync(ClaimsPrincipal principal, string code)
    {
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, AppCode(code)))
        {
            return null;
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount);
        await signIn.RefreshSignInAsync(user);
        AccountTelemetry.Record(AccountTelemetry.TwoFactorEnabled, user);
        return [.. codes!];
    }

    /// <summary>New recovery codes with a valid code (AK-8.4); null for a wrong one.</summary>
    public async Task<IReadOnlyList<string>?> NewRecoveryCodesAsync(ClaimsPrincipal principal, string code)
    {
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        if (!await users.GetTwoFactorEnabledAsync(user) || !await ValidCodeAsync(user, code))
        {
            return null;
        }

        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount);
        AccountTelemetry.Record(AccountTelemetry.RecoveryCodes, user);
        return [.. codes!];
    }

    /// <summary>Switches off with a valid code (AK-8.4): also the key and the recovery codes go.</summary>
    public async Task<bool> DisableTwoFactorAsync(ClaimsPrincipal principal, string code)
    {
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        if (!await users.GetTwoFactorEnabledAsync(user) || !await ValidCodeAsync(user, code))
        {
            return false;
        }

        await SwitchOffAsync(users, user);
        await signIn.RefreshSignInAsync(user);
        AccountTelemetry.Record(AccountTelemetry.TwoFactorDisabled, user);
        return true;
    }

    /// <summary>Off, without key and recovery codes, with a new security stamp; also for the reset by an administrator (AK-8.5).</summary>
    public static async Task SwitchOffAsync(UserManager<WeibelUser> users, WeibelUser user)
    {
        ArgumentNullException.ThrowIfNull(users);
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.RemoveAuthenticationTokenAsync(user, AuthenticatorKeyProvider, AuthenticatorKeyName);

        // No codes: replaces the stored ones with an empty list.
        await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 0);
    }

    /// <summary>The six digits of the app, with or without spaces.</summary>
    public static string AppCode(string code) => new([.. (code ?? string.Empty).Where(char.IsDigit)]);

    /// <summary>Recovery codes as identity writes them: upper case, with the dash.</summary>
    public static string RecoveryCode(string code) =>
        new([.. (code ?? string.Empty).Where(character => !char.IsWhiteSpace(character)).Select(char.ToUpperInvariant)]);

    private async Task<bool> ValidCodeAsync(WeibelUser user, string code) =>
        (AppCode(code).Length == 6 && await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, AppCode(code)))
        || (await users.RedeemTwoFactorRecoveryCodeAsync(user, RecoveryCode(code))).Succeeded;

    private static SignInOutcome Failed(Microsoft.AspNetCore.Identity.SignInResult result, WeibelUser user)
    {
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
