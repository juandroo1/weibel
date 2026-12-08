using Microsoft.Playwright;

namespace Weibel.Browser.Tests;

/// <summary>
/// Chromium of Playwright, in Swiss German so date and time fields show <c>08.12.2026</c> and <c>10:00</c>. Locally a missing browser skips the tests with the command that installs it; in the CI
/// (<c>CI=true</c>) it fails them.
/// </summary>
internal static class Browsers
{
    public static async Task<(IPlaywright Playwright, IBrowser Browser)> LaunchAsync()
    {
        var playwright = await Playwright.CreateAsync();
        try
        {
            return (playwright, await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true, Args = ["--lang=de-CH"] }));
        }
        catch (PlaywrightException exception) when (exception.Message.Contains("Executable doesn't exist", StringComparison.Ordinal)
            && !string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
        {
            playwright.Dispose();
            Assert.Skip("Chromium von Playwright fehlt. Installieren: pwsh tests/Weibel.Browser.Tests/bin/Debug/net10.0/playwright.ps1 install chromium");
            throw;
        }
    }
}
