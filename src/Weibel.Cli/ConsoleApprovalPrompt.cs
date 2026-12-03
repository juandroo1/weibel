using System.Globalization;

using Weibel.Workflow.Runs;

namespace Weibel.Cli;

/// <summary>
/// The approval in the terminal (AK-6.1, AK-6.4): shows briefing, travel and «Prüfvermerk», then asks: approve,
/// reject with comment, or later. Without a terminal, at the end of the input or on Ctrl+C the run waits.
/// </summary>
public sealed class ConsoleApprovalPrompt(TextWriter output, TextReader input, bool interactive) : IApprovalPrompt
{
    public async ValueTask<ApprovalChoice> AskAsync(string runId, ApprovalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await output.WriteLineAsync(request.Markdown.TrimEnd());
        await output.WriteLineAsync();
        await output.WriteLineAsync(string.Create(
            CultureInfo.InvariantCulture,
            $"Lauf {runId} · Faktencheck {(request.Passed ? "bestanden" : "mit Vermerken")} · bisher {request.Rejections} von höchstens {request.MaxRejections} Ablehnungen"));
        if (!interactive)
        {
            await output.WriteLineAsync("Kein Terminal: keine Rückfrage.");
            return ApprovalChoice.Later;
        }

        while (true)
        {
            await output.WriteAsync("Freigeben [f] · Ablehnen mit Kommentar [a] · Später [s]: ");
            switch ((await ReadLineAsync(cancellationToken))?.Trim().ToLowerInvariant())
            {
                case null or "s":
                    return ApprovalChoice.Later;
                case "f":
                    return ApprovalChoice.Approve;
                case "a":
                    while (true)
                    {
                        await output.WriteAsync("Kommentar für den Autor: ");
                        var comment = (await ReadLineAsync(cancellationToken))?.Trim();
                        if (comment is null)
                        {
                            return ApprovalChoice.Later;
                        }

                        if (comment.Length > 0)
                        {
                            return ApprovalChoice.Reject(comment);
                        }

                        await output.WriteLineAsync("Eine Ablehnung braucht einen Kommentar.");
                    }

                default:
                    await output.WriteLineAsync("Bitte f, a oder s eingeben.");
                    break;
            }
        }
    }

    /// <summary>A line, or null at the end of the input or on Ctrl+C (the read itself cannot be cancelled).</summary>
    private async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(input.ReadLine, CancellationToken.None).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            await output.WriteLineAsync();
            return null;
        }
    }
}
