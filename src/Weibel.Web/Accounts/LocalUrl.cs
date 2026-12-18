namespace Weibel.Web.Accounts;

/// <summary>Where the sign-in may lead back to (AK-1.1): only addresses of the web UI itself.</summary>
public static class LocalUrl
{
    public static string Safe(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || returnUrl[0] != '/'
            || (returnUrl.Length > 1 && (returnUrl[1] == '/' || returnUrl[1] == '\\'))
            || returnUrl.Any(char.IsControl)
            || !Uri.IsWellFormedUriString(returnUrl, UriKind.Relative))
        {
            return "/";
        }

        return returnUrl;
    }
}
