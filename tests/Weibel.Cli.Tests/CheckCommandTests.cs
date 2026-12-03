using Weibel.Core.Mcp;
using Weibel.Tests.Shared;

namespace Weibel.Cli.Tests;

/// <summary><c>weibel check</c> against both mocks in-process: output and exit code.</summary>
public class CheckCommandTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(
        McpServerCheck check, IReadOnlyDictionary<string, string?>? variables = null, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await WeibelCli.RunAsync(
            args, output, error, name => variables?.GetValueOrDefault(name), check, Token);
        return (exitCode, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task Both_servers_ok_gives_exit_code_0()
    {
        await using var parlament = new MockServer("parlament");
        await using var perron = new MockServer("perron");
        var check = new McpServerCheck(server => server.Id == "parlament" ? parlament.CreateClient() : perron.CreateClient());

        var (exitCode, output, error) = await RunAsync(check, args: ["check"]);

        Assert.Equal(ExitCodes.Ok, exitCode);
        Assert.Equal("", error);
        var lines = output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^Parlament-RAG +ok +frag-das-parlament 0\.1\.0 · Protokoll \S+ · 3 Tools · \d+ ms \(http://127\.0\.0\.1:8000/mcp\)$", lines[0]);
        Assert.Matches(@"^Perron +ok +perron-rich 1\.0\.0 · Protokoll \S+ · 3 Tools · \d+ ms \(http://127\.0\.0\.1:8080/mcp\)$", lines[1]);
    }

    [Fact]
    public async Task One_unreachable_server_gives_exit_code_1_and_names_it()
    {
        await using var parlament = new MockServer("parlament");
        var check = new McpServerCheck(server => server.Id == "parlament" ? parlament.CreateClient() : new HttpClient());
        var variables = new Dictionary<string, string?> { ["PERRON_MCP_URL"] = "http://127.0.0.1:1/mcp" };

        var (exitCode, output, _) = await RunAsync(check, variables, "check");

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("Parlament-RAG ", output, StringComparison.Ordinal);
        Assert.Matches(@"(?m)^Perron +Fehler +.+\(http://127\.0\.0\.1:1/mcp\)\r?$", output);
    }

    [Fact]
    public async Task Invalid_configuration_gives_exit_code_1_without_connecting()
    {
        var connections = 0;
        var check = new McpServerCheck(_ =>
        {
            connections++;
            return new HttpClient();
        });

        var (exitCode, output, error) = await RunAsync(check, new Dictionary<string, string?> { ["WEIBEL_MCP_TIMEOUT_SECONDS"] = "abc" }, "check");

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Equal("", output);
        Assert.StartsWith("WEIBEL_MCP_TIMEOUT_SECONDS muss", error, StringComparison.Ordinal);
        Assert.Equal(0, connections);
    }

    [Fact]
    public async Task Unknown_command_gives_exit_code_1()
    {
        var (exitCode, _, error) = await RunAsync(new McpServerCheck(), args: ["frobnicate"]);

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("--help", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_tools_are_listed()
    {
        var server = new McpServerDefinition("perron", "Perron", new Uri("http://mock-perron:8080/mcp"), McpSettings.PerronTools);
        var result = new McpCheckResult(server, "perron-rich", "1.0.0", "2025-06-18", ["find_stops"], ["plan_trip", "get_departures"], TimeSpan.Zero, null);

        Assert.Equal("Perron        Fehler  es fehlen Tools: plan_trip, get_departures (http://mock-perron:8080/mcp)", CheckCommand.Format(result));
    }
}
