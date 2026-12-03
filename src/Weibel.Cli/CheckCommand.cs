using System.Diagnostics;
using System.Globalization;

using Microsoft.Extensions.Configuration;

using Weibel.Core;
using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Mcp;
using Weibel.Core.Telemetry;

namespace Weibel.Cli;

/// <summary>
/// <c>weibel check</c>: is the configuration valid, are both MCP servers reachable with the expected tools, and does
/// every configured model answer (skipped with <c>--no-model</c>)? Everything runs in one trace.
/// </summary>
public sealed class CheckCommand(IConfiguration configuration, CliServices services)
{
    private const int LabelWidth = 14;

    public async Task<int> RunAsync(bool skipModels, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        WeibelConfiguration config;
        try
        {
            config = WeibelConfiguration.Load(configuration);
        }
        catch (WeibelConfigurationException exception)
        {
            await error.WriteLineAsync("Konfiguration ungültig:");
            foreach (var line in exception.Message.Split(Environment.NewLine))
            {
                await error.WriteLineAsync($"  {line}");
            }

            return ExitCodes.Error;
        }

        using var telemetry = services.StartTelemetry(config.Telemetry);
        string traceId;
        bool ok;
        using (var activity = WeibelTelemetry.Source.StartActivity("weibel.check"))
        {
            traceId = activity?.TraceId.ToString() ?? "-";
            await output.WriteLineAsync(Line("Konfiguration", "ok", DescribeConfiguration(config)));

            var mcp = Task.WhenAll(config.McpSettings.Servers.Select(server => CheckServerAsync(server, config.McpSettings.Timeout, cancellationToken)));
            var models = skipModels
                ? Task.FromResult(Array.Empty<ModelCheckResult>())
                : Task.WhenAll(config.Models.Distinct.Select(model => services.ModelCheck.RunAsync(config, model, cancellationToken)));
            var (serverResults, modelResults) = (await mcp, await models);

            foreach (var result in serverResults)
            {
                await output.WriteLineAsync(Format(result));
            }

            if (skipModels)
            {
                await output.WriteLineAsync(Line("Modell", "–", "übersprungen (--no-model)"));
            }

            foreach (var result in modelResults)
            {
                await output.WriteLineAsync(Format(result));
            }

            ok = serverResults.All(result => result.IsOk) && modelResults.All(result => result.IsOk);
            activity?.SetStatus(ok ? ActivityStatusCode.Ok : ActivityStatusCode.Error);
        }

        var dashboard = string.IsNullOrWhiteSpace(config.Telemetry.OtlpEndpoint) ? "nicht exportiert (OTEL_EXPORTER_OTLP_ENDPOINT fehlt)" : "im Aspire Dashboard";
        await output.WriteLineAsync(Line("Trace", "", $"{traceId} ({dashboard})"));
        return ok ? ExitCodes.Ok : ExitCodes.Error;
    }

    private async Task<McpCheckResult> CheckServerAsync(McpServerDefinition server, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var activity = WeibelTelemetry.Source.StartActivity($"mcp.check {server.Id}");
        activity?.SetTag("mcp.server", server.Id);
        var result = await services.McpCheck.RunAsync(server, timeout, cancellationToken);
        activity?.SetStatus(result.IsOk ? ActivityStatusCode.Ok : ActivityStatusCode.Error, result.Error);
        return result;
    }

    private static string Line(string label, string status, string text) => $"{label.PadRight(LabelWidth)}{status,-8}{text}".TrimEnd();

    private static string DescribeConfiguration(WeibelConfiguration config)
    {
        var backend = config.Llm.Kind == LlmBackend.ClaudeCode ? "claude-code (Claude-Abo über die Claude-Code-CLI)" : "api (Anthropic API)";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Backend {backend} · Budget {config.Budget.MaxCostUsd:0.00} USD und {config.Budget.MaxLlmCalls} LLM-Aufrufe pro Lauf");
    }

    public static string Format(McpCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var name = result.Server.DisplayName;
        var url = result.Server.Endpoint;

        if (result.Error is not null)
        {
            return Line(name, "Fehler", $"{result.Error} ({url})");
        }

        if (result.MissingTools.Count > 0)
        {
            return Line(name, "Fehler", $"es fehlen Tools: {string.Join(", ", result.MissingTools)} ({url})");
        }

        var milliseconds = result.Duration.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
        return Line(name, "ok", $"{result.ServerName} {result.ServerVersion} · Protokoll {result.ProtocolVersion} · "
            + $"{result.ToolNames.Count} Tools · {milliseconds} ms ({url})");
    }

    public static string Format(ModelCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var milliseconds = result.Duration.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
        if (result.Error is not null)
        {
            var hint = result.Backend == LlmBackend.ClaudeCode ? " · ohne Modellprüfung: --no-model" : "";
            return Line("Modell", "Fehler", $"{result.Model}: {FirstLine(result.Error)}{hint}");
        }

        var usage = result.Usage!;
        var cost = string.Create(CultureInfo.InvariantCulture, $"{usage.CostUsd:0.0000} USD");
        var costNote = usage.CostEstimated ? $"≈ {cost} (Schätzung, Abo)" : cost;
        return Line("Modell", "ok", $"{result.Model} · Antwort «{Shorten(result.Answer)}» · {milliseconds} ms · "
            + $"{usage.InputTokens + usage.OutputTokens} Tokens · {costNote}");
    }

    private static string FirstLine(string text) => text.Split('\n')[0].Trim();

    private static string Shorten(string? text)
    {
        var line = FirstLine(text ?? "");
        return line.Length <= 20 ? line : line[..20] + "…";
    }
}
