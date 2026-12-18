namespace Weibel.Web.Accounts;

/// <summary>The two roles of identity (spec 004, plan.md, section 3), created at start.</summary>
public static class WeibelRoles
{
    public const string Administrator = "Administrator";

    public const string User = "Benutzer";

    public static IReadOnlyList<string> All { get; } = [Administrator, User];
}
