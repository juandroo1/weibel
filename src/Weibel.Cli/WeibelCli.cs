using System.CommandLine;

using Microsoft.Extensions.Configuration;

namespace Weibel.Cli;

/// <summary>Command tree of <c>weibel</c>. Further commands follow with their tasks: brief, resume and runs (2.6).</summary>
public static class WeibelCli
{
    /// <param name="args">Command-line arguments.</param>
    /// <param name="output">Receives the command result.</param>
    /// <param name="error">Receives usage and configuration errors.</param>
    /// <param name="configuration">Settings of plan.md, section 7 (environment variables; tests pass their own).</param>
    /// <param name="services">MCP check, model check and telemetry; tests pass mocks.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public static async Task<int> RunAsync(
        string[] args,
        TextWriter output,
        TextWriter error,
        IConfiguration configuration,
        CliServices services,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(error);

        var root = new RootCommand(
            "Weibel: Briefing und Anreiseplan für einen Termin im Bundeshaus, mit Faktencheck und Freigabe.");

        var noModel = new Option<bool>("--no-model") { Description = "Ohne Modellprüfung (kein LLM-Aufruf, keine Kosten)." };
        var check = new Command(
            "check",
            "Prüft die Konfiguration, ob die MCP-Server von Parlament-RAG und Perron erreichbar sind und die erwarteten Tools anbieten, "
            + "und ob jedes konfigurierte Modell antwortet (ein kurzer Aufruf pro Modell).")
        {
            noModel,
        };
        check.SetAction((result, token) => new CheckCommand(configuration, services).RunAsync(result.GetValue(noModel), output, error, token));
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
