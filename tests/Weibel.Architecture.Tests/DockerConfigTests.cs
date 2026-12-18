using System.Text.Json;
using System.Text.RegularExpressions;

using YamlDotNet.Serialization;

namespace Weibel.Architecture.Tests;

/// <summary>Docker setup as described in CLAUDE.md (section Docker) and plan.md, section 3.</summary>
public partial class DockerConfigTests
{
    private static readonly IReadOnlyDictionary<string, object> Compose = ReadCompose();

    private static IReadOnlyDictionary<string, object> ReadCompose()
    {
        var root = new DeserializerBuilder().Build().Deserialize<Dictionary<object, object>>(Repository.ReadText("docker-compose.yml"));
        return Map(root["services"]).ToDictionary(service => (string)service.Key, service => service.Value, StringComparer.Ordinal);
    }

    private static Dictionary<object, object> Map(object node) => Assert.IsType<Dictionary<object, object>>(node);

    private static List<string> Strings(object? node) =>
        node is null ? [] : [.. Assert.IsType<List<object>>(node).Select(item => item.ToString()!)];

    private static Dictionary<object, object> Service(string name) => Map(Compose[name]);

    private static object? Get(Dictionary<object, object> map, string key) => map.TryGetValue(key, out var value) ? value : null;

    [Fact]
    public void Services_are_the_ones_from_claude_md()
    {
        Assert.Equal(
            ["aspire-dashboard", "evals", "mock-parlament", "mock-perron", "weibel", "weibel-web"],
            Compose.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("aspire-dashboard", new string[0])]
    [InlineData("weibel", new string[0])]
    [InlineData("mock-parlament", new[] { "evals", "test" })]
    [InlineData("mock-perron", new[] { "evals", "test" })]
    [InlineData("evals", new[] { "evals" })]
    [InlineData("weibel-web", new[] { "web" })]
    public void Profiles_match_the_plan(string service, string[] profiles)
    {
        Assert.Equal(profiles, Strings(Get(Service(service), "profiles")));
    }

    [Fact]
    public void Ports_are_bound_to_localhost_only()
    {
        var ports = Compose.Values.SelectMany(service => Strings(Get(Map(service), "ports"))).ToList();

        Assert.NotEmpty(ports);
        Assert.All(ports, port => Assert.StartsWith("127.0.0.1:", port, StringComparison.Ordinal));
    }

    [Fact]
    public void Aspire_dashboard_is_pinned_and_reachable_on_localhost_only()
    {
        var dashboard = Service("aspire-dashboard");

        Assert.Matches(@"^mcr\.microsoft\.com/dotnet/aspire-dashboard:\d+\.\d+\.\d+$", (string)dashboard["image"]);
        // UI, and OTLP for local runs outside Docker (task 2.6).
        Assert.Equal(["127.0.0.1:18888:18888", "127.0.0.1:4317:18889"], Strings(dashboard["ports"]));
    }

    [Theory]
    [InlineData("weibel")]
    [InlineData("evals")]
    public void Clients_reach_the_host_and_read_the_env_file(string service)
    {
        var definition = Service(service);

        Assert.Contains("host.docker.internal:host-gateway", Strings(Get(definition, "extra_hosts")));
        var envFile = Map(Assert.Single(Assert.IsType<List<object>>(definition["env_file"])));
        Assert.Equal(".env", envFile["path"]);
        Assert.Equal("false", envFile["required"]);
        var environment = Map(definition["environment"]);
        Assert.Equal("${PARLAMENT_MCP_URL:-http://host.docker.internal:8000/mcp}", environment["PARLAMENT_MCP_URL"]);
        Assert.Equal("${PERRON_MCP_URL:-http://host.docker.internal:8080/mcp}", environment["PERRON_MCP_URL"]);
    }

    [Fact]
    public void Weibel_keeps_its_data_in_the_volume()
    {
        Assert.Contains("weibel-data:/data", Strings(Get(Service("weibel"), "volumes")));
    }

    [Fact]
    public void Web_runs_with_accounts_and_keeps_database_and_keys_in_the_volume()
    {
        // Spec 004, AK-7.1 and AK-7.2: without sign-in only on loopback, so the container always uses accounts.
        var web = Service("weibel-web");

        Assert.Equal("accounts", Map(web["environment"])["WEIBEL_WEB_AUTH"]);
        Assert.Contains("weibel-data:/data", Strings(Get(web, "volumes")));
    }

    [Theory]
    [InlineData("mock-parlament", "parlament", 18081)]
    [InlineData("mock-perron", "perron", 18082)]
    public void Mocks_serve_the_fixtures_read_only_and_have_a_healthcheck(string service, string server, int hostPort)
    {
        var definition = Service(service);

        Assert.Equal("mocks", Map(definition["build"])["target"]);
        Assert.Equal(server, Map(definition["environment"])["WEIBEL_MOCK_SERVER"]);
        Assert.Contains("./tests/fixtures:/fixtures:ro", Strings(Get(definition, "volumes")));
        // For local evals with the subscription backend, on the loopback interface only.
        Assert.Equal([$"127.0.0.1:{hostPort}:8080"], Strings(Get(definition, "ports")));
        Assert.Contains("--healthcheck", Strings(Map(definition["healthcheck"])["test"]));
        Assert.True(File.Exists(Repository.PathOf($"tests/fixtures/{server}/server.json")));
    }

    [Fact]
    public void No_secret_is_set_in_compose()
    {
        Assert.DoesNotContain("ANTHROPIC_API_KEY", Repository.ReadText("docker-compose.yml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Dockerfile_builds_with_the_sdk_from_global_json()
    {
        var sdk = JsonDocument.Parse(Repository.ReadText("global.json")).RootElement.GetProperty("sdk").GetProperty("version").GetString();

        Assert.Contains($"FROM mcr.microsoft.com/dotnet/sdk:{sdk} AS build", Repository.ReadText("Dockerfile"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("weibel", "runtime", "weibel.dll")]
    [InlineData("evals", "runtime", "Weibel.Evals.dll")]
    [InlineData("mocks", "aspnet", "Weibel.Mocks.dll")]
    public void Runtime_targets_run_as_non_root(string target, string image, string entryPoint)
    {
        var stage = Stages()[target];

        Assert.StartsWith($"FROM mcr.microsoft.com/dotnet/{image}:10.0 AS {target}", stage, StringComparison.Ordinal);
        var user = stage.IndexOf("USER $APP_UID", StringComparison.Ordinal);
        var entry = stage.IndexOf($"ENTRYPOINT [\"dotnet\", \"{entryPoint}\"]", StringComparison.Ordinal);
        Assert.True(user >= 0 && entry > user, $"{target}: USER $APP_UID must come before the entry point");
    }

    [Fact]
    public void Compose_targets_exist_in_the_dockerfile()
    {
        var targets = Compose.Values
            .Select(service => Get(Map(service), "build"))
            .OfType<Dictionary<object, object>>()
            .Select(build => (string)build["target"]);

        Assert.All(targets, target => Assert.Contains(target, Stages().Keys));
    }

    [Fact]
    public void Dockerignore_keeps_secrets_and_build_output_out_of_the_context()
    {
        var entries = Repository.ReadText(".dockerignore").ReplaceLineEndings("\n").Split('\n');

        Assert.Subset(entries.ToHashSet(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal) { ".git", "bin/", "obj/", "evals/results/", "data/", ".env" });
    }

    private static Dictionary<string, string> Stages()
    {
        var dockerfile = Repository.ReadText("Dockerfile").ReplaceLineEndings("\n");
        var starts = FromLine().Matches(dockerfile).ToList();

        return starts.ToDictionary(
            match => match.Groups[1].Value,
            match =>
            {
                var next = starts.FirstOrDefault(other => other.Index > match.Index);
                return dockerfile[match.Index..(next?.Index ?? dockerfile.Length)];
            },
            StringComparer.Ordinal);
    }

    [GeneratedRegex(@"^FROM \S+ AS (\S+)$", RegexOptions.Multiline)]
    private static partial Regex FromLine();
}
