using Microsoft.Extensions.Configuration;

using Weibel.Core;
using Weibel.Core.Configuration;

namespace Weibel.Cli;

internal static class CliConfiguration
{
    /// <summary>The validated configuration, or null after writing every error.</summary>
    public static async Task<WeibelConfiguration?> LoadAsync(IConfiguration configuration, TextWriter error)
    {
        try
        {
            return WeibelConfiguration.Load(configuration);
        }
        catch (WeibelConfigurationException exception)
        {
            await error.WriteLineAsync("Konfiguration ungültig:");
            foreach (var line in exception.Message.Split(Environment.NewLine))
            {
                await error.WriteLineAsync($"  {line}");
            }

            return null;
        }
    }
}
