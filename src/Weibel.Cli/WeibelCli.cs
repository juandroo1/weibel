using System.CommandLine;

using Weibel.Core.Mcp;

namespace Weibel.Cli;

/// <summary>Command tree of <c>weibel</c>. Further commands follow with their tasks: brief, resume and runs (2.6).</summary>
public static class WeibelCli
{
    /// <param name="args">Command-line arguments.</param>
    /// <param name="output">Receives the command result.</param>
    /// <param name="error">Receives usage and configuration errors.</param>
    /// <param name="getVariable">Reads environment variables; tests pass their own values.</param>
    /// <param name="mcpCheck">Checks one MCP server; tests pass one bound to an in-process mock.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public static async Task<int> RunAsync(
        string[] args,
        TextWriter output,
        TextWriter error,
        Func<string, string?> getVariable,
        McpServerCheck mcpCheck,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(error);

        var root = new RootCommand(
            "Weibel: Briefing und Anreiseplan für einen Termin im Bundeshaus, mit Faktencheck und Freigabe.");

        var check = new Command("check", "Prüft, ob die MCP-Server von Parlament-RAG und Perron erreichbar sind und die erwarteten Tools anbieten.");
        check.SetAction((_, token) => new CheckCommand(mcpCheck, getVariable).RunAsync(output, error, token));
        root.Subcommands.Add(check);

        var parseResult = root.Parse(args);
        if (parseResult.Errors.Count > 0)
        {
            foreach (var parseError in parseResult.Errors)
            {
                await error.WriteLineAsync(parseError.Message);
            }

            await error.WriteLineAsync("Hilfe mit --help.");
            return ExitCodes.Error;
        }

        return await parseResult.InvokeAsync(new InvocationConfiguration { Output = output, Error = error }, cancellationToken);
    }
}
