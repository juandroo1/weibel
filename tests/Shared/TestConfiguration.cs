using Microsoft.Extensions.Configuration;

namespace Weibel.Tests.Shared;

/// <summary>Configuration from fixed values instead of environment variables.</summary>
internal static class TestConfiguration
{
    public static IConfiguration From(params (string Name, string? Value)[] variables) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(variables.Select(variable => KeyValuePair.Create(variable.Name, variable.Value)))
            .Build();

    public static IConfiguration From(IReadOnlyDictionary<string, string?>? variables) =>
        From([.. (variables ?? new Dictionary<string, string?>()).Select(pair => (pair.Key, pair.Value))]);
}
