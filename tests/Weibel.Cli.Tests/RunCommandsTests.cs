using Microsoft.Extensions.AI;

using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Workflow.Runs;

namespace Weibel.Cli.Tests;

/// <summary><c>weibel brief</c>, <c>resume</c> and <c>runs</c> against both mocks in-process, with fake models (AK-6.4, AK-1.3).</summary>
public class RunCommandsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly string[] Brief =
        ["brief", "--date", "2026-12-08", "--time", "10:00", "--from", "Muri bei Bern", "--topic", "Ausbau Bahninfrastruktur"];

    private sealed record Result(int ExitCode, string Output, string Error);

    /// <param name="input">What the human types at the approval; null: no terminal.</param>
    private static Task<Result> RunAsync(RunFixture fixture, string? input, AgentBackends? backends, (string, string?)[]? variables, params string[] args) =>
        RunAsync(fixture, input, backends, variables, Token, args);

    private static async Task<Result> RunAsync(
        RunFixture fixture, string? input, AgentBackends? backends, (string, string?)[]? variables, CancellationToken cancellationToken, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var services = new CliServices(new McpServerCheck(fixture.Http), new ModelCheck(), _ => new NoTelemetry())
        {
            Clock = new FixedTimeProvider(RunFixture.Now),
            McpHttp = fixture.Http,
            Backends = backends ?? RunFixture.Backends(),
            Prompt = writer => new ConsoleApprovalPrompt(writer, new StringReader(input ?? ""), input is not null),
        };
        var exitCode = await WeibelCli.RunAsync(args, output, error, TestConfiguration.From(fixture.Variables(variables ?? [])), services, cancellationToken);
        return new Result(exitCode, output.ToString().ReplaceLineEndings("\n"), error.ToString().ReplaceLineEndings("\n"));
    }

    private static Task<Result> RunAsync(RunFixture fixture, string? input, params string[] args) => RunAsync(fixture, input, null, null, args);

    private static string RunIdOf(Result result) => result.Output.Split(' ', ':', '\n').First(word => RunId.TryParse(word, out _));

    [Fact]
    public async Task An_invalid_request_gets_no_run()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, null, "brief", "--date", "2026-12-01", "--time", "25:00", "--from", "Muri bei Bern");

        Assert.Equal(ExitCodes.Error, result.ExitCode);
        Assert.StartsWith("Anfrage ungültig:\n  ", result.Error, StringComparison.Ordinal);
        Assert.Empty(await fixture.Store.ListAsync(Token));
    }

    [Fact]
    public async Task No_wait_prints_the_run_id_and_exits_with_2()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, "f\n", [.. Brief, "--no-wait"]);

        Assert.Equal(ExitCodes.AwaitingApproval, result.ExitCode);
        var runId = RunIdOf(result);
        Assert.Equal($"Lauf {runId}: Recherche und Reise laufen …\nLauf {runId} wartet auf Freigabe. Fortsetzen mit: weibel resume {runId}\n", result.Output);

        var runs = await RunAsync(fixture, null, "runs");
        var lines = runs.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("run-id               Status", lines[0], StringComparison.Ordinal);
        Assert.Matches($@"^{runId}\s+wartet auf Freigabe\s+08\.12\.2026 10:00\s+0\.\d{{4}}\s+03\.12\.2026 09:00\s+Ausbau Bahninfrastruktur$", lines[1]);
    }

    [Fact]
    public async Task Without_a_terminal_the_view_is_shown_and_the_run_waits()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, null, Brief);

        Assert.Equal(ExitCodes.AwaitingApproval, result.ExitCode);
        Assert.Contains("# Briefing: Ausbau Bahninfrastruktur", result.Output, StringComparison.Ordinal);
        Assert.Contains("· Faktencheck bestanden · bisher 0 von höchstens 3 Ablehnungen\nKein Terminal: keine Rückfrage.\n", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interactive_rejection_needs_a_comment_and_approval_ends_the_run()
    {
        await using var fixture = new RunFixture();
        var author = RunFixture.Author();

        var result = await RunAsync(fixture, "x\na\n\nBitte Ständerat ergänzen.\nf\n", RunFixture.Backends(author), null, Brief);

        Assert.Equal(ExitCodes.Ok, result.ExitCode);
        Assert.Contains("Bitte f, a oder s eingeben.", result.Output, StringComparison.Ordinal);
        Assert.Contains("Kommentar für den Autor: Eine Ablehnung braucht einen Kommentar.", result.Output, StringComparison.Ordinal);
        Assert.Contains("bisher 1 von höchstens 3 Ablehnungen", result.Output, StringComparison.Ordinal);
        var runDirectory = Path.Combine(fixture.Data.FullName, "runs", RunIdOf(result));
        Assert.EndsWith(
            $"Lauf {RunIdOf(result)}: freigegeben. Ausgabe:\n  {Path.Combine(runDirectory, "briefing.md")}\n  {Path.Combine(runDirectory, "anreise.ics")}\n  {Path.Combine(runDirectory, "run-report.json")}\n",
            result.Output,
            StringComparison.Ordinal);
        Assert.Equal(2, author.Requests.Count);
        Assert.Contains("Bitte Ständerat ergänzen.", author.Requests[1].Messages.Last().Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Later_and_end_of_input_leave_the_run_waiting()
    {
        await using var fixture = new RunFixture();

        var later = await RunAsync(fixture, "s\n", Brief);
        var endOfInput = await RunAsync(fixture, "", Brief);

        Assert.Equal((ExitCodes.AwaitingApproval, ExitCodes.AwaitingApproval), (later.ExitCode, endOfInput.ExitCode));
    }

    [Fact]
    public async Task Resume_approves_or_rejects_without_asking()
    {
        await using var fixture = new RunFixture();
        var first = RunIdOf(await RunAsync(fixture, null, [.. Brief, "--no-wait"]));
        var second = RunIdOf(await RunAsync(fixture, null, [.. Brief, "--no-wait"]));

        var approved = await RunAsync(fixture, null, "resume", first, "--approve");
        var rejected = await RunAsync(fixture, null, "resume", second, "--reject", "Kürzer, bitte.");

        Assert.Equal(ExitCodes.Ok, approved.ExitCode);
        Assert.StartsWith($"Lauf {first}: freigegeben. Ausgabe:\n  ", approved.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(fixture.Data.FullName, "runs", first, "run-report.json")));
        Assert.False(File.Exists(Path.Combine(fixture.Data.FullName, "runs", second, "briefing.md")));
        Assert.Equal((ExitCodes.AwaitingApproval, $"Lauf {second} wartet auf Freigabe. Fortsetzen mit: weibel resume {second}\n"), (rejected.ExitCode, rejected.Output));
        var runs = (await RunAsync(fixture, null, "runs")).Output;
        Assert.Matches($@"{first}\s+freigegeben\s", runs);
    }

    [Fact]
    public async Task Resume_asks_interactively_without_a_decision()
    {
        await using var fixture = new RunFixture();
        var runId = RunIdOf(await RunAsync(fixture, null, [.. Brief, "--no-wait"]));

        var result = await RunAsync(fixture, "f\n", "resume", runId);

        Assert.Equal(ExitCodes.Ok, result.ExitCode);
        Assert.Contains("# Briefing: Ausbau Bahninfrastruktur", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("kein-lauf", "Ungültige run-id «kein-lauf» (Format yyyyMMdd-HHmmss-xxxx, siehe weibel runs).")]
    [InlineData("20261203-090000-abcd", "Lauf 20261203-090000-abcd: Fehler: Lauf 20261203-090000-abcd nicht gefunden.")]
    public async Task Resume_of_an_unknown_run_fails(string runId, string message)
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, null, "resume", runId, "--approve");

        Assert.Equal((ExitCodes.Error, message + "\n"), (result.ExitCode, result.Error));
    }

    [Theory]
    [InlineData("Entweder --approve oder --reject, nicht beides.", "--approve", "--reject", "x")]
    [InlineData("--reject braucht einen Kommentar für den Autor.", "--reject", " ")]
    public async Task Resume_rejects_contradicting_options(string message, params string[] options)
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, null, ["resume", "20261203-090000-abcd", .. options]);

        Assert.Equal((ExitCodes.Error, message + "\n"), (result.ExitCode, result.Error));
    }

    [Fact]
    public async Task The_budget_ends_brief_with_exit_code_3()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, "f\n", null, [("WEIBEL_BUDGET_MAX_LLM_CALLS", "4")], Brief);

        Assert.Equal(ExitCodes.BudgetExceeded, result.ExitCode);
        Assert.Matches(@"^Lauf \S+ abgebrochen: Budget erreicht: 4 von höchstens 4 LLM-Aufrufen \(WEIBEL_BUDGET_MAX_LLM_CALLS\)\. Der Checkpoint bleibt zur Analyse erhalten\.\n$", result.Error);
        Assert.Contains("abgebrochen (Budget)", (await RunAsync(fixture, null, "runs")).Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ctrl_c_during_the_run_ends_it_as_cancelled()
    {
        await using var fixture = new RunFixture();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var backends = RunFixture.Backends() with { Research = new CancellingChatClient(cancellation) };

        var result = await RunAsync(fixture, "f\n", backends, null, cancellation.Token, Brief);

        Assert.Equal(ExitCodes.Error, result.ExitCode);
        Assert.Matches(@"^Lauf \S+ abgebrochen\. Der Checkpoint bleibt zur Analyse erhalten\.\n$", result.Error);
        var runs = await RunAsync(fixture, null, "runs");
        Assert.Matches(@"\n\S+\s+abgebrochen\s+08\.12\.2026", runs.Output);
        Assert.DoesNotContain("(Budget)", runs.Output, StringComparison.Ordinal);
    }

    /// <summary>Stands for Ctrl+C: cancels the run's token at the first LLM call.</summary>
    private sealed class CancellingChatClient(CancellationTokenSource cancellation) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Das Token des Laufs kommt nicht beim Modell an.");
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    [Fact]
    public async Task Runs_without_runs_says_so()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, null, "runs");

        Assert.Equal((ExitCodes.Ok, $"Keine Läufe in {Path.Combine(fixture.Data.FullName, "runs")}.\n"), (result.ExitCode, result.Output));
    }

    private sealed class NoTelemetry : IDisposable
    {
        public void Dispose()
        {
        }
    }

    [Fact]
    public async Task Brief_goes_on_without_a_server_that_is_down_and_says_so()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(fixture, null, null, [("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString())], [.. Brief, "--no-wait"]);

        Assert.Equal(ExitCodes.AwaitingApproval, result.ExitCode);
        Assert.StartsWith("Perron nicht erreichbar: ", result.Error, StringComparison.Ordinal);
        Assert.EndsWith(" Der Lauf geht ohne Anreise weiter.\n", result.Error, StringComparison.Ordinal);
        Assert.Contains("wartet auf Freigabe", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Brief_without_both_servers_starts_no_run()
    {
        await using var fixture = new RunFixture();

        var result = await RunAsync(
            fixture, null, null,
            [("PARLAMENT_MCP_URL", fixture.Parlament.Endpoint("parlament-ausfall").ToString()), ("PERRON_MCP_URL", fixture.Perron.Endpoint("perron-ausfall").ToString())],
            Brief);

        Assert.Equal(ExitCodes.Error, result.ExitCode);
        Assert.Equal("", result.Output);
        Assert.Contains("Parlament-RAG nicht erreichbar: ", result.Error, StringComparison.Ordinal);
        Assert.EndsWith("Ohne beide Server ist kein Briefing möglich.\n", result.Error, StringComparison.Ordinal);
        Assert.Empty(await fixture.Store.ListAsync(Token));
    }
}
