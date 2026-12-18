using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

using Weibel.Core.Telemetry;

namespace Weibel.Web.Hosting;

/// <summary>
/// The only log output of the web UI (spec 004, decision log, task 1.1): like the simple console format, with every
/// message and exception filtered by <see cref="SecretRedaction"/>, so no API key reaches a log.
/// </summary>
public sealed class RedactingConsoleFormatter() : ConsoleFormatter(FormatterName)
{
    public const string FormatterName = "weibel";

    private const string Indent = "      ";

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        ArgumentNullException.ThrowIfNull(textWriter);
        var message = logEntry.Formatter?.Invoke(logEntry.State, logEntry.Exception);
        if (message is null && logEntry.Exception is null)
        {
            return;
        }

        textWriter.Write($"{Level(logEntry.LogLevel)}: {logEntry.Category}[{logEntry.EventId.Id}]{Environment.NewLine}");
        if (!string.IsNullOrEmpty(message))
        {
            textWriter.Write(Indent + SecretRedaction.Redact(message)!.ReplaceLineEndings(Environment.NewLine + Indent) + Environment.NewLine);
        }

        if (logEntry.Exception is not null)
        {
            textWriter.Write(SecretRedaction.Redact(logEntry.Exception.ToString()) + Environment.NewLine);
        }
    }

    private static string Level(LogLevel level) => level switch
    {
        LogLevel.Trace => "trce",
        LogLevel.Debug => "dbug",
        LogLevel.Information => "info",
        LogLevel.Warning => "warn",
        LogLevel.Error => "fail",
        LogLevel.Critical => "crit",
        _ => "none",
    };
}
