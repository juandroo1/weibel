namespace Weibel.Web.Hosting;

/// <summary>Operating modes of the web UI (spec 004, plan.md, section 2).</summary>
public enum WebAuthMode
{
    /// <summary>No sign-in, backend and models from the configuration, all briefings visible; only on loopback (AK-7.1).</summary>
    Local,

    /// <summary>Accounts with sign-in, the key and model of each person, only their own briefings.</summary>
    Accounts,
}

/// <summary>Reads <c>WEIBEL_WEB_AUTH</c> (AK-7.2).</summary>
public static class WebAuth
{
    public const string Variable = "WEIBEL_WEB_AUTH";

    /// <summary>
    /// The mode, or null with an error for an invalid value. Not set: <see cref="WebAuthMode.Local"/> with the defaults
    /// of <c>dotnet run</c> (<see cref="LocalDefaults.Flag"/>), otherwise <see cref="WebAuthMode.Accounts"/>.
    /// </summary>
    public static WebAuthMode? Resolve(IConfiguration configuration, out string? error)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        error = null;
        var value = configuration[Variable]?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return string.Equals(configuration[LocalDefaults.Flag], "true", StringComparison.OrdinalIgnoreCase) ? WebAuthMode.Local : WebAuthMode.Accounts;
        }

        if (string.Equals(value, "local", StringComparison.OrdinalIgnoreCase))
        {
            return WebAuthMode.Local;
        }

        if (string.Equals(value, "accounts", StringComparison.OrdinalIgnoreCase))
        {
            return WebAuthMode.Accounts;
        }

        error = $"{Variable}: «{value}» ist keine Betriebsart; erlaubt sind local und accounts.";
        return null;
    }

    /// <summary>The mode for registering services; an invalid value counts as accounts, the start stops anyway.</summary>
    public static WebAuthMode Of(IConfiguration configuration) => Resolve(configuration, out _) ?? WebAuthMode.Accounts;
}
