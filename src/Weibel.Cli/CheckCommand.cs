using System.Globalization;

using Weibel.Core;
using Weibel.Core.Mcp;

namespace Weibel.Cli;

/// <summary><c>weibel check</c>: are both MCP servers reachable and do they offer the expected tools?</summary>
public sealed class CheckCommand(McpServerCheck check, Func<string, string?> getVariable)
{
    public async Task<int> RunAsync(TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        McpSettings settings;
        try
        {
            settings = McpSettings.FromEnvironment(getVariable);
        }
        catch (WeibelConfigurationException exception)
        {
            await error.WriteLineAsync(exception.Message);
            return ExitCodes.Error;
        }

        var results = await Task.WhenAll(settings.Servers.Select(server => check.RunAsync(server, settings.Timeout, cancellationToken)));

        foreach (var result in results)
        {
            await output.WriteLineAsync(Format(result));
        }

        return results.All(result => result.IsOk) ? ExitCodes.Ok : ExitCodes.Error;
    }

    public static string Format(McpCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var name = result.Server.DisplayName.PadRight(14);
        var url = result.Server.Endpoint;

        if (result.Error is not null)
        {
            return $"{name}Fehler  {result.Error} ({url})";
        }

        if (result.MissingTools.Count > 0)
        {
            return $"{name}Fehler  es fehlen Tools: {string.Join(", ", result.MissingTools)} ({url})";
        }

        var milliseconds = result.Duration.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
        return $"{name}ok      {result.ServerName} {result.ServerVersion} · Protokoll {result.ProtocolVersion} · "
            + $"{result.ToolNames.Count} Tools · {milliseconds} ms ({url})";
    }
}
