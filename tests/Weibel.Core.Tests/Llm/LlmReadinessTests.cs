using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Llm.ClaudeCode;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests.Llm;

/// <summary>Readiness of the language model without a model call (spec 003, AK-6.1), with a fake process runner.</summary>
public class LlmReadinessTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_cli_is_ready_when_it_answers_with_its_version()
    {
        var runner = FakeVersionRunner.Answering(new ProcessResult(0, "2.1.339 (Claude Code)\n", ""));

        var result = await new LlmReadiness(new LlmOptions(), inContainer: false, runner).CheckAsync(Token);

        Assert.True(result.IsReady);
        Assert.Equal("Claude-Abo bereit (Claude-Code-CLI 2.1.339 (Claude Code)).", result.Message);
        Assert.Equal("claude-code: claude 2.1.339 (Claude Code)", result.Detail);
        var call = Assert.Single(runner.Calls);
        Assert.Equal("claude", call.FileName);
        Assert.Equal(["--version"], call.Arguments);
        Assert.Null(call.Stdin);
    }

    [Fact]
    public async Task The_configured_executable_is_checked()
    {
        var runner = FakeVersionRunner.Answering(new ProcessResult(0, "2.1.339 (Claude Code)", ""));

        await new LlmReadiness(new LlmOptions { ClaudeExecutable = @"C:\tools\claude.exe" }, inContainer: false, runner).CheckAsync(Token);

        Assert.Equal(@"C:\tools\claude.exe", Assert.Single(runner.Calls).FileName);
    }

    [Fact]
    public async Task Without_the_cli_in_the_container_it_says_to_start_locally_or_use_the_api()
    {
        var result = await new LlmReadiness(new LlmOptions(), inContainer: true, FakeVersionRunner.Missing()).CheckAsync(Token);

        Assert.False(result.IsReady);
        Assert.Equal(
            "Im Container gibt es das Claude-Abo nicht. Starte die Web-UI lokal mit `dotnet run --project src/Weibel.Web` oder verwende das Backend `api`.",
            result.Message);
        Assert.Equal("claude-code: 'claude' nicht gefunden (im Container).", result.Detail);
    }

    [Fact]
    public async Task Without_the_cli_locally_it_says_to_install_it()
    {
        var result = await new LlmReadiness(new LlmOptions(), inContainer: false, FakeVersionRunner.Missing()).CheckAsync(Token);

        Assert.False(result.IsReady);
        Assert.Equal("Die Claude-Code-CLI wurde nicht gefunden. Installiere sie und melde dich an, oder setze WEIBEL_CLAUDE_EXECUTABLE.", result.Message);
        Assert.Equal("claude-code: 'claude' nicht gefunden.", result.Detail);
    }

    [Fact]
    public async Task A_failing_cli_is_not_ready_with_its_exit_code_and_first_error_line()
    {
        var runner = FakeVersionRunner.Answering(new ProcessResult(3, "", "Error: broken install\nat line 2\n"));

        var result = await new LlmReadiness(new LlmOptions(), inContainer: false, runner).CheckAsync(Token);

        Assert.False(result.IsReady);
        Assert.Equal("Die Claude-Code-CLI startet nicht (Exit-Code 3). Prüfe die Installation mit `claude --version`.", result.Message);
        Assert.Equal("claude-code: 'claude --version' endete mit Exit-Code 3: Error: broken install", result.Detail);
    }

    [Fact]
    public async Task A_hanging_cli_is_not_ready_after_the_timeout()
    {
        var runner = new FakeVersionRunner(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult(0, "", "");
        });

        var result = await new LlmReadiness(new LlmOptions(), inContainer: false, runner, TimeSpan.FromMilliseconds(50)).CheckAsync(Token);

        Assert.False(result.IsReady);
        Assert.Equal("Die Claude-Code-CLI antwortet nicht. Prüfe die Installation mit `claude --version`.", result.Message);
        Assert.Equal("claude-code: 'claude --version' antwortete nicht innerhalb von 0 Sekunden.", result.Detail);
    }

    [Fact]
    public async Task Cancelling_the_check_is_no_result()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var runner = new FakeVersionRunner(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult(0, "", "");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new LlmReadiness(new LlmOptions(), inContainer: false, runner).CheckAsync(cancelled.Token));
    }

    [Fact]
    public async Task The_api_is_ready_with_a_key_and_never_shows_it()
    {
        var runner = FakeVersionRunner.Missing();
        var options = new LlmOptions { Backend = LlmOptions.Api, ApiKey = "sk-ant-geheim-123" };

        var result = await new LlmReadiness(options, inContainer: true, runner).CheckAsync(Token);

        Assert.True(result.IsReady);
        Assert.DoesNotContain("geheim", result.Message + result.Detail, StringComparison.Ordinal);
        Assert.Empty(runner.Calls);
    }

    [Fact]
    public async Task The_api_without_a_key_is_not_ready()
    {
        var result = await new LlmReadiness(new LlmOptions { Backend = LlmOptions.Api, ApiKey = " " }, inContainer: false).CheckAsync(Token);

        Assert.False(result.IsReady);
        Assert.Contains("ANTHROPIC_API_KEY", result.Message, StringComparison.Ordinal);
    }
}
