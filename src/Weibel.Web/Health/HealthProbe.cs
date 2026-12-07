using Weibel.Web.Hosting;

namespace Weibel.Web.Health;

/// <summary>
/// <c>dotnet Weibel.Web.dll --healthcheck</c>: the Docker healthcheck, since the runtime image has no curl. Asks
/// <c>/health</c> of the first configured address on the loopback interface; exit code 0 on HTTP 200.
/// </summary>
public static class HealthProbe
{
    public const string Argument = "--healthcheck";

    public static async Task<int> RunAsync(IConfiguration configuration)
    {
        var first = new WebOptions { Urls = configuration["WEIBEL_WEB_URLS"] is { Length: > 0 } urls ? urls : new WebOptions().Urls }.UrlList[0];
        var local = first.Replace("://+", "://127.0.0.1", StringComparison.Ordinal)
            .Replace("://*", "://127.0.0.1", StringComparison.Ordinal)
            .Replace("://0.0.0.0", "://127.0.0.1", StringComparison.Ordinal)
            .Replace("://[::]", "://127.0.0.1", StringComparison.Ordinal);
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var response = await client.GetAsync(new Uri(new Uri(local), HealthEndpoint.Path));
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or UriFormatException)
        {
            await Console.Error.WriteLineAsync($"Web-UI nicht erreichbar: {exception.Message}");
            return 1;
        }
    }
}
