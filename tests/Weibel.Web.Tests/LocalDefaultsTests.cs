using Microsoft.Extensions.Configuration;

using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary><c>dotnet run --project src/Weibel.Web</c> uses <c>data/</c> of the repository and the local dashboard (spec 003, AK-6.4).</summary>
public class LocalDefaultsTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, LocalDefaults.RootMarker)))
        {
            directory = directory.Parent!;
        }

        return directory.FullName;
    }

    private static string ProjectFolder => Path.Combine(RepositoryRoot(), "src", "Weibel.Web");

    private static IConfiguration Configure(params (string Name, string? Value)[] environment)
    {
        var builder = new ConfigurationManager();
        builder.AddInMemoryCollection(environment.Select(entry => KeyValuePair.Create(entry.Name, entry.Value)));
        LocalDefaults.Apply(builder, builder, ProjectFolder);
        return builder;
    }

    [Fact]
    public void With_the_flag_of_the_launch_profile_runs_go_to_data_of_the_repository_and_traces_to_the_dashboard()
    {
        var configuration = Configure((LocalDefaults.Flag, "true"));

        Assert.Equal(Path.Combine(RepositoryRoot(), "data"), configuration["WEIBEL_DATA_DIR"]);
        Assert.Equal("http://127.0.0.1:4317", configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
    }

    [Fact]
    public void Set_environment_variables_win()
    {
        var configuration = Configure((LocalDefaults.Flag, "true"), ("WEIBEL_DATA_DIR", @"D:\weibel-daten"), ("OTEL_EXPORTER_OTLP_ENDPOINT", ""));

        Assert.Equal(@"D:\weibel-daten", configuration["WEIBEL_DATA_DIR"]);
        Assert.Equal("", configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
    }

    [Fact]
    public void Without_the_flag_nothing_changes()
    {
        var configuration = Configure();

        Assert.Null(configuration["WEIBEL_DATA_DIR"]);
        Assert.Null(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
    }

    [Fact]
    public void Outside_the_repository_there_are_no_defaults() =>
        Assert.Null(LocalDefaults.For(Path.GetPathRoot(Path.GetTempPath())!));

    [Fact]
    public void The_launch_profile_sets_only_the_flag()
    {
        var profile = File.ReadAllText(Path.Combine(ProjectFolder, "Properties", "launchSettings.json"));

        Assert.Contains($"\"{LocalDefaults.Flag}\": \"true\"", profile, StringComparison.Ordinal);
        Assert.DoesNotContain("WEIBEL_DATA_DIR", profile, StringComparison.Ordinal);
        Assert.DoesNotContain("OTEL_EXPORTER_OTLP_ENDPOINT", profile, StringComparison.Ordinal);
    }
}
