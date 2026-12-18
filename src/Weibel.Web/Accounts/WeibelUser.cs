using Microsoft.AspNetCore.Identity;

namespace Weibel.Web.Accounts;

/// <summary>An account of the mode <c>accounts</c> (spec 004, plan.md, section 3).</summary>
public sealed class WeibelUser : IdentityUser
{
    /// <summary>The model of a new account (AK-4.1).</summary>
    public const string DefaultModel = "claude-sonnet-5-5";

    /// <summary>The API key, encrypted with Data Protection (plan.md, section 4); null without a key.</summary>
    public string? ApiKeyProtected { get; set; }

    /// <summary>The last four characters of the key, for <c>sk-ant-…abcd</c>.</summary>
    public string? ApiKeyHint { get; set; }

    public DateTimeOffset? ApiKeyCheckedAt { get; set; }

    /// <summary>One model for all roles (AK-4.1).</summary>
    public string Model { get; set; } = DefaultModel;

    /// <summary>Cost limit per briefing in USD; null: the default of the server (AK-4.6).</summary>
    public decimal? MaxCostUsd { get; set; }

    /// <summary>Set with a one-time password; every page leads to «Passwort festlegen» until it is changed (AK-2.4).</summary>
    public bool MustChangePassword { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSignInAt { get; set; }
}
