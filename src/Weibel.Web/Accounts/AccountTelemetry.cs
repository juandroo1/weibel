using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

using Weibel.Core.Telemetry;

namespace Weibel.Web.Accounts;

/// <summary>
/// Spans of sign-in, sign-out, failed sign-in, lockout, setup and password (AK-9.4): with a pseudonymous id of the
/// account, never with e-mail address, password or key.
/// </summary>
public static class AccountTelemetry
{
    public const string SourceName = WeibelTelemetry.SourceName + ".Accounts";

    /// <summary>Tag with the pseudonym of the account.</summary>
    public const string AccountTag = "weibel.account";

    public const string SignIn = "account.sign_in";
    public const string SignInFailed = "account.sign_in_failed";
    public const string LockedOut = "account.locked_out";
    public const string SignOut = "account.sign_out";
    public const string Setup = "account.setup";
    public const string PasswordChanged = "account.password_changed";
    public const string Created = "account.created";
    public const string Locked = "account.locked";
    public const string Unlocked = "account.unlocked";
    public const string RoleChanged = "account.role_changed";
    public const string OneTimePassword = "account.one_time_password";
    public const string Deleted = "account.deleted";
    public const string TwoFactorEnabled = "account.two_factor_enabled";
    public const string TwoFactorDisabled = "account.two_factor_disabled";
    public const string RecoveryCodes = "account.recovery_codes";
    public const string TwoFactorReset = "account.two_factor_reset";
    public const string ApiKeySaved = "account.api_key_saved";
    public const string ApiKeyDeleted = "account.api_key_deleted";
    public const string ApiKeyRejected = "account.api_key_rejected";
    public const string SettingsChanged = "account.settings_changed";

    /// <summary>The model a person chose (AK-4.1).</summary>
    public const string ModelTag = "weibel.model";

    /// <summary>Result of a failed check of a key (e.g. <c>invalid</c>), never the key.</summary>
    public const string OutcomeTag = "weibel.outcome";

    /// <summary>Tag with the pseudonym of the administrator who acted on the account.</summary>
    public const string ActorTag = "weibel.actor";

    public static readonly ActivitySource Source = new(SourceName);

    /// <summary>One span for an event; without an account (unknown e-mail address) also without the tag.</summary>
    public static void Record(string name, WeibelUser? user) => Record(name, user?.Id);

    /// <summary>One span for an event on an account; with the administrator who acted, if any.</summary>
    public static void Record(string name, string? accountId, string? actorId = null, string? outcome = null, string? model = null)
    {
        using var activity = Source.StartActivity(name, ActivityKind.Internal);
        if (activity is null)
        {
            return;
        }

        if (accountId is not null)
        {
            activity.SetTag(AccountTag, Pseudonym(accountId));
        }

        if (actorId is not null)
        {
            activity.SetTag(ActorTag, Pseudonym(actorId));
        }

        if (outcome is not null)
        {
            activity.SetTag(OutcomeTag, outcome);
        }

        if (model is not null)
        {
            activity.SetTag(ModelTag, model);
        }
    }

    /// <summary>The first 16 hex digits of SHA-256 of the account id: the same account, the same pseudonym.</summary>
    public static string Pseudonym(string userId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(userId)))[..16];
}
