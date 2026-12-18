using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Weibel.Web.Accounts;

/// <summary>Claims of an account beyond those of identity: whether the password must be set first (AK-2.4).</summary>
public sealed class AccountClaims(UserManager<WeibelUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<WeibelUser, IdentityRole>(users, roles, options)
{
    public const string MustChangePassword = "weibel:passwort-festlegen";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(WeibelUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.MustChangePassword)
        {
            identity.AddClaim(new Claim(MustChangePassword, "true"));
        }

        return identity;
    }
}
