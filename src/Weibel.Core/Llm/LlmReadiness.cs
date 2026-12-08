using Weibel.Core.Configuration;
using Weibel.Core.Llm.ClaudeCode;

namespace Weibel.Core.Llm;

/// <summary>
/// Whether the language model can answer, checked without a model call (spec 003, AK-6.1).
/// <paramref name="Message"/> is for the user (what is wrong and what to do), <paramref name="Detail"/> the technical
/// reason for <c>/health</c> and the technical details of a page.
/// </summary>
public sealed record LlmReadinessResult(bool IsReady, string Message, string Detail);

/// <summary>
/// Readiness of the configured backend (plan.md of spec 003, section 2): with <c>claude-code</c> the Claude Code CLI
/// is started with <c>--version</c> (no model call, no cost); with <c>api</c> the key must be set. Whether the CLI is
/// signed in is not checked.
/// </summary>
public sealed class LlmReadiness(LlmOptions options, bool inContainer, IProcessRunner? runner = null, TimeSpan? timeout = null)
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    public const string ContainerMessage =
        "Im Container gibt es das Claude-Abo nicht. Starte die Web-UI lokal mit `dotnet run --project src/Weibel.Web` oder verwende das Backend `api`.";

    private readonly LlmOptions options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly IProcessRunner runner = runner ?? new SystemProcessRunner();
    private readonly TimeSpan timeout = timeout ?? DefaultTimeout;

    public async Task<LlmReadinessResult> CheckAsync(CancellationToken cancellationToken)
    {
        if (options.Kind == LlmBackend.Api)
        {
            // The configuration does not load without a key; checked here as well, never shown.
            return string.IsNullOrWhiteSpace(options.ApiKey)
                ? new LlmReadinessResult(false, "Für die Anthropic API fehlt der Schlüssel. Setze ANTHROPIC_API_KEY.", "api: ANTHROPIC_API_KEY ist nicht gesetzt.")
                : new LlmReadinessResult(true, "Anthropic API bereit.", "api: ANTHROPIC_API_KEY gesetzt.");
        }

        var executable = options.ClaudeExecutable;
        var spec = new ProcessSpec(executable, ["--version"], null, Environment.CurrentDirectory, ClaudeCodeChatClient.Environment());
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            var result = await runner.RunAsync(spec, limit.Token);
            if (result.ExitCode != 0)
            {
                var reason = FirstLine(result.Stderr) ?? FirstLine(result.Stdout) ?? "keine Ausgabe";
                return new LlmReadinessResult(
                    false,
                    $"Die Claude-Code-CLI startet nicht (Exit-Code {result.ExitCode}). Prüfe die Installation mit `{executable} --version`.",
                    $"claude-code: '{executable} --version' endete mit Exit-Code {result.ExitCode}: {reason}");
            }

            var version = FirstLine(result.Stdout) ?? "Version unbekannt";
            return new LlmReadinessResult(true, $"Claude-Abo bereit (Claude-Code-CLI {version}).", $"claude-code: {executable} {version}");
        }
        catch (FileNotFoundException)
        {
            return new LlmReadinessResult(
                false,
                inContainer
                    ? ContainerMessage
                    : "Die Claude-Code-CLI wurde nicht gefunden. Installiere sie und melde dich an, oder setze WEIBEL_CLAUDE_EXECUTABLE.",
                $"claude-code: '{executable}' nicht gefunden{(inContainer ? " (im Container)" : "")}.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new LlmReadinessResult(
                false,
                $"Die Claude-Code-CLI antwortet nicht. Prüfe die Installation mit `{executable} --version`.",
                $"claude-code: '{executable} --version' antwortete nicht innerhalb von {timeout.TotalSeconds:0} Sekunden.");
        }
    }

    private static string? FirstLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
}
