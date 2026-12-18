using System.Net;

namespace Weibel.Web.Hosting;

/// <summary>
/// AK-5.1: outside a container the web UI listens only on the loopback interface. In a container it listens in the
/// container network; Compose publishes the port only on 127.0.0.1.
/// </summary>
public static class LoopbackGuard
{
    /// <summary>Set by the official .NET images.</summary>
    public static bool InContainer(IConfiguration configuration) =>
        string.Equals(configuration?["DOTNET_RUNNING_IN_CONTAINER"], "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>One message per address that may not be used; empty when all are fine.</summary>
    public static IReadOnlyList<string> Check(IReadOnlyList<string> urls, bool inContainer)
    {
        ArgumentNullException.ThrowIfNull(urls);
        var errors = new List<string>();
        foreach (var url in urls)
        {
            // Kestrel's wildcards (+, *) are no valid host names for Uri.
            var parsable = url.Replace("://+", "://wildcard.invalid", StringComparison.Ordinal).Replace("://*", "://wildcard.invalid", StringComparison.Ordinal);
            if (!Uri.TryCreate(parsable, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            {
                errors.Add($"WEIBEL_WEB_URLS: «{url}» ist keine gültige HTTP-Adresse.");
            }
            else if (!inContainer && !IsLoopback(uri.Host))
            {
                errors.Add($"WEIBEL_WEB_URLS: «{url}» ist keine Loopback-Adresse; ausserhalb eines Containers lauscht die Web-UI nur auf 127.0.0.1.");
            }
        }

        return errors;
    }

    /// <summary>
    /// AK-7.1 of spec 004: without sign-in only on loopback, also in a container. One message per other address;
    /// addresses that are no valid URL are reported by <see cref="Check"/>.
    /// </summary>
    public static IReadOnlyList<string> CheckLocalMode(IReadOnlyList<string> urls)
    {
        ArgumentNullException.ThrowIfNull(urls);
        return [.. urls
            .Where(url => Uri.TryCreate(url.Replace("://+", "://wildcard.invalid", StringComparison.Ordinal).Replace("://*", "://wildcard.invalid", StringComparison.Ordinal), UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https" && !IsLoopback(uri.Host))
            .Select(url => $"{WebAuth.Variable}=local ist nur an 127.0.0.1 erlaubt, nicht an «{url}»; mit Anmeldung: {WebAuth.Variable}=accounts.")];
    }

    private static bool IsLoopback(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));
}
