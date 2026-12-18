using System.Security.Claims;
using System.Security.Cryptography;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace Weibel.Web.Accounts;

/// <summary>What the account shows of a key (AK-3.3): never the key, only its last four characters.</summary>
public sealed record ApiKeyState(string? Hint, DateTimeOffset? CheckedAt, bool Unreadable)
{
    public bool Present => Hint is not null;

    public string Masked => $"sk-ant-…{Hint}";
}

/// <summary>
/// The own API key of a person (spec 004, US-3): checked before storing (AK-3.1), stored only encrypted with Data
/// Protection (AK-3.3), replaced and deleted (AK-3.4). A singleton with one scope per action, as the account page
/// is interactive.
/// </summary>
public sealed class ApiKeyStore(IServiceScopeFactory scopes, IDataProtectionProvider protection, IApiKeyCheck check, TimeProvider time)
{
    public const string Purpose = "Weibel.ApiKey.v1";

    private readonly IDataProtector protector = protection.CreateProtector(Purpose);

    public async Task<ApiKeyState> StateAsync(ClaimsPrincipal principal)
    {
        await using var scope = scopes.CreateAsyncScope();
        var user = await UserAsync(scope, principal);
        if (user?.ApiKeyProtected is null)
        {
            return new(null, null, false);
        }

        return new(user.ApiKeyHint, user.ApiKeyCheckedAt, !Readable(user.ApiKeyProtected));
    }

    /// <summary>Checks the key and stores it only if it is valid; the result says why not.</summary>
    public async Task<ApiKeyCheckResult> SaveAsync(ClaimsPrincipal principal, string key, CancellationToken cancellationToken)
    {
        var clean = Clean(key);
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");

        var result = await check.CheckAsync(clean, cancellationToken);
        if (!result.IsValid)
        {
            AccountTelemetry.Record(AccountTelemetry.ApiKeyRejected, user.Id, outcome: Outcome(result.Outcome));
            return result;
        }

        user.ApiKeyProtected = protector.Protect(clean);
        user.ApiKeyHint = clean[^4..];
        user.ApiKeyCheckedAt = time.GetUtcNow();
        await users.UpdateAsync(user);
        AccountTelemetry.Record(AccountTelemetry.ApiKeySaved, user);
        return result;
    }

    public async Task DeleteAsync(ClaimsPrincipal principal)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        user.ApiKeyProtected = null;
        user.ApiKeyHint = null;
        user.ApiKeyCheckedAt = null;
        await users.UpdateAsync(user);
        AccountTelemetry.Record(AccountTelemetry.ApiKeyDeleted, user);
    }

    /// <summary>A pasted key without spaces and line breaks.</summary>
    public static string Clean(string? key) => new([.. (key ?? string.Empty).Where(character => !char.IsWhiteSpace(character))]);

    public static string Outcome(ApiKeyCheckOutcome outcome) => outcome switch
    {
        ApiKeyCheckOutcome.Valid => "valid",
        ApiKeyCheckOutcome.Invalid => "invalid",
        ApiKeyCheckOutcome.NoPermission => "no_permission",
        ApiKeyCheckOutcome.ModelMissing => "model_missing",
        _ => "unreachable",
    };

    /// <summary>False when the key ring is lost: the key must be stored again.</summary>
    private bool Readable(string protectedKey)
    {
        try
        {
            protector.Unprotect(protectedKey);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static Task<WeibelUser?> UserAsync(AsyncServiceScope scope, ClaimsPrincipal principal) =>
        scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>().GetUserAsync(principal);
}
