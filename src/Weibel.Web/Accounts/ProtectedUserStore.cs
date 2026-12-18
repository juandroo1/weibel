using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Weibel.Web.Accounts;

/// <summary>
/// The store of identity with the authenticator key and the recovery codes encrypted by Data Protection (plan.md,
/// section 3; decision log, task 0.5): a copy of the database alone does not give the second factor. Identity would
/// keep both as plain text in <c>AspNetUserTokens</c>.
/// </summary>
public sealed class ProtectedUserStore(WeibelDbContext context, IDataProtectionProvider protection, IdentityErrorDescriber? describer = null)
    : UserStore<WeibelUser, IdentityRole, WeibelDbContext>(context, describer)
{
    public const string Purpose = "Weibel.Identity.Tokens";

    /// <summary>Login provider and names of identity's own tokens.</summary>
    private const string Provider = "[AspNetUserStore]";
    private const string RecoveryCodes = "RecoveryCodes";

    private readonly IDataProtector protector = protection.CreateProtector(Purpose);

    public override Task SetAuthenticatorKeyAsync(WeibelUser user, string key, CancellationToken cancellationToken) =>
        base.SetAuthenticatorKeyAsync(user, protector.Protect(key), cancellationToken);

    public override async Task<string?> GetAuthenticatorKeyAsync(WeibelUser user, CancellationToken cancellationToken) =>
        Unprotect(await base.GetAuthenticatorKeyAsync(user, cancellationToken));

    public override Task ReplaceCodesAsync(WeibelUser user, IEnumerable<string> recoveryCodes, CancellationToken cancellationToken) =>
        SetTokenAsync(user, Provider, RecoveryCodes, protector.Protect(string.Join(';', recoveryCodes)), cancellationToken);

    public override async Task<bool> RedeemCodeAsync(WeibelUser user, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        var codes = await CodesAsync(user, cancellationToken);
        if (!codes.Contains(code, StringComparer.Ordinal))
        {
            return false;
        }

        await ReplaceCodesAsync(user, codes.Where(stored => !string.Equals(stored, code, StringComparison.Ordinal)), cancellationToken);
        return true;
    }

    public override async Task<int> CountCodesAsync(WeibelUser user, CancellationToken cancellationToken) =>
        (await CodesAsync(user, cancellationToken)).Length;

    private async Task<string[]> CodesAsync(WeibelUser user, CancellationToken cancellationToken) =>
        Unprotect(await GetTokenAsync(user, Provider, RecoveryCodes, cancellationToken)) is { Length: > 0 } joined
            ? joined.Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [];

    private string? Unprotect(string? value) => string.IsNullOrEmpty(value) ? value : protector.Unprotect(value);
}
