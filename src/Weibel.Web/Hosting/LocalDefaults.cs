using Microsoft.Extensions.Configuration.Memory;

namespace Weibel.Web.Hosting;

/// <summary>
/// Defaults for <c>dotnet run --project src/Weibel.Web</c> (spec 003, AK-6.4): the runs in <c>data/</c> of the
/// repository, as with the CLI, and the traces to the local Aspire Dashboard. The launch profile only sets
/// <see cref="Flag"/>; the values go in with the lowest priority, so set environment variables win. Values in
/// <c>launchSettings.json</c> itself would replace them (plan.md of spec 003, decision log).
/// </summary>
public static class LocalDefaults
{
    public const string Flag = "WEIBEL_WEB_LOCAL_DEFAULTS";

    /// <summary>File that marks the root of the repository.</summary>
    public const string RootMarker = "Weibel.slnx";

    public const string OtlpEndpoint = "http://127.0.0.1:4317";

    /// <summary>Adds the defaults below all other sources when the launch profile asks for them.</summary>
    public static void Apply(IConfigurationBuilder configuration, IConfiguration current, string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(current);
        if (!string.Equals(current[Flag], "true", StringComparison.OrdinalIgnoreCase) || For(contentRoot) is not { } values)
        {
            return;
        }

        configuration.Sources.Insert(0, new MemoryConfigurationSource { InitialData = values });
    }

    /// <summary>The defaults for a content root inside the repository, or null outside of it.</summary>
    public static IReadOnlyDictionary<string, string?>? For(string contentRoot)
    {
        for (var directory = new DirectoryInfo(contentRoot); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, RootMarker)))
            {
                return new Dictionary<string, string?>
                {
                    ["WEIBEL_DATA_DIR"] = Path.Combine(directory.FullName, "data"),
                    ["OTEL_EXPORTER_OTLP_ENDPOINT"] = OtlpEndpoint,
                };
            }
        }

        return null;
    }
}
