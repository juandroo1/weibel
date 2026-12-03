using System.CommandLine;

using Microsoft.Extensions.Configuration;

using Weibel.Core.Requests;

namespace Weibel.Cli;

/// <summary>Command tree of <c>weibel</c>: check, brief, resume and runs.</summary>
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

        var commands = new RunCommands(configuration, services);
        root.Subcommands.Add(BriefCommand(commands, output, error));
        root.Subcommands.Add(ResumeCommand(commands, output, error));
        var runs = new Command("runs", "Listet alle Läufe mit Status, Termin und Kosten, die neuesten zuerst.");
        runs.SetAction((_, token) => commands.ListAsync(output, error, token));
        root.Subcommands.Add(runs);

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

    private static Command BriefCommand(RunCommands commands, TextWriter output, TextWriter error)
    {
        var date = new Option<string>("--date") { Description = "Datum des Termins, yyyy-MM-dd.", Required = true };
        var time = new Option<string>("--time") { Description = "Uhrzeit des Termins in Zürich, HH:mm.", Required = true };
        var from = new Option<string>("--from") { Description = "Startort, z. B. «Muri bei Bern».", Required = true };
        var to = new Option<string>("--to") { Description = $"Zielhaltestelle (Standard {BriefingRequest.DefaultDestination})." };
        var topic = new Option<string>("--topic") { Description = "Thema des Termins." };
        var business = new Option<string>("--business") { Description = "Geschäftsnummer, z. B. 24.012; hat Vorrang vor dem Thema." };
        var language = new Option<string>("--language") { Description = "Sprache des Briefings: de (Standard) oder fr." };
        var buffer = new Option<int?>("--buffer") { Description = $"Minuten zwischen Ankunft und Termin (Standard {BriefingRequest.DefaultBufferMinutes})." };
        var noWait = new Option<bool>("--no-wait") { Description = "Nicht nach der Freigabe fragen: run-id ausgeben, Exit-Code 2." };
        var command = new Command("brief", "Erstellt Briefing und Anreiseplan für einen Termin im Bundeshaus und fragt nach der Freigabe.")
        {
            date, time, from, to, topic, business, language, buffer, noWait,
        };
        command.SetAction((result, token) => commands.BriefAsync(
            new BriefingInput
            {
                Date = result.GetValue(date),
                Time = result.GetValue(time),
                From = result.GetValue(from),
                To = result.GetValue(to),
                Topic = result.GetValue(topic),
                BusinessNumber = result.GetValue(business),
                Language = result.GetValue(language),
                BufferMinutes = result.GetValue(buffer),
            },
            result.GetValue(noWait),
            output,
            error,
            token));
        return command;
    }

    private static Command ResumeCommand(RunCommands commands, TextWriter output, TextWriter error)
    {
        var runId = new Argument<string>("run-id") { Description = "Der Lauf, z. B. 20270302-094512-7f3a (siehe weibel runs)." };
        var approve = new Option<bool>("--approve") { Description = "Freigeben ohne Rückfrage." };
        var reject = new Option<string>("--reject") { Description = "Ablehnen mit diesem Kommentar für den Autor, ohne Rückfrage." };
        var command = new Command("resume", "Setzt einen Lauf fort, der auf die Freigabe wartet, und fragt nach der Freigabe.")
        {
            runId, approve, reject,
        };
        command.SetAction((result, token) => commands.ResumeAsync(result.GetValue(runId)!, result.GetValue(approve), result.GetValue(reject), output, error, token));
        return command;
    }
}
