using YamlDotNet.Serialization;

namespace Weibel.Architecture.Tests;

/// <summary>GitHub Actions workflow as described in CLAUDE.md (section CI).</summary>
public class CiConfigTests
{
    private static readonly Dictionary<object, object> Workflow =
        new DeserializerBuilder().Build().Deserialize<Dictionary<object, object>>(Repository.ReadText(".github/workflows/ci.yml"));

    private static Dictionary<object, object> Map(object? node) => Assert.IsType<Dictionary<object, object>>(node);

    private static List<Dictionary<object, object>> Steps(string job) =>
        [.. Assert.IsType<List<object>>(Map(Map(Workflow["jobs"])[job])["steps"]).Select(Map)];

    private static List<string> Commands(string job) =>
        [.. Steps(job).Where(step => step.ContainsKey("run")).Select(step => ((string)step["run"]).ReplaceLineEndings(" ").Trim())];

    private static Dictionary<object, object> Step(string job, string name) =>
        Assert.Single(Steps(job), step => (string)step["name"] == name);

    [Fact]
    public void Runs_on_pull_requests_pushes_to_main_and_manually_with_read_only_token()
    {
        var on = Map(Workflow["on"]);

        Assert.True(on.ContainsKey("pull_request"));
        Assert.Equal(["main"], Assert.IsType<List<object>>(Map(on["push"])["branches"]));
        Assert.True(on.ContainsKey("workflow_dispatch"));
        Assert.Equal("read", Map(Workflow["permissions"])["contents"]);
    }

    [Fact]
    public void Build_test_job_builds_without_warnings_checks_format_and_tests()
    {
        Assert.Equal("global.json", Map(Step("build-test", "Set up .NET (version from global.json)")["with"])["global-json-file"]);
        Assert.Equal(
            ["dotnet restore", "dotnet build -warnaserror --no-restore", "dotnet format --verify-no-changes --no-restore", "dotnet test --no-build"],
            Commands("build-test"));
    }

    [Fact]
    public void Docker_job_builds_starts_the_mocks_checks_and_cleans_up()
    {
        var commands = Commands("docker");

        Assert.Equal("docker compose --profile evals build", commands[0]);
        Assert.StartsWith("docker compose --profile test up -d --wait", commands[1], StringComparison.Ordinal);
        Assert.Equal(
            "docker compose run --rm -e PARLAMENT_MCP_URL=http://mock-parlament:8080/mcp -e PERRON_MCP_URL=http://mock-perron:8080/mcp weibel check --no-model",
            commands[2]);
        Assert.Equal("docker compose --profile evals --profile test down -v", commands[^1]);
        Assert.Equal("always()", Step("docker", "Stop and remove")["if"]);
    }

    [Fact]
    public void Smoke_test_never_uses_an_api_key()
    {
        Assert.DoesNotContain("ANTHROPIC_API_KEY", Repository.ReadText(".github/workflows/ci.yml"), StringComparison.Ordinal);
        Assert.DoesNotContain("secrets.", Repository.ReadText(".github/workflows/ci.yml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Actions_are_pinned_to_a_major_version()
    {
        var uses = Map(Workflow["jobs"]).Keys
            .SelectMany(job => Steps((string)job))
            .Where(step => step.ContainsKey("uses"))
            .Select(step => (string)step["uses"])
            .ToList();

        Assert.NotEmpty(uses);
        Assert.All(uses, action => Assert.Matches(@"^[a-z-]+/[a-z-]+@v\d+$", action));
    }
}
