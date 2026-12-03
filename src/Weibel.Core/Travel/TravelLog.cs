using System.Collections.Concurrent;
using System.Text.Json;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Travel;

/// <summary>One result of a Perron tool in this run.</summary>
/// <param name="Trips">The connections, for <c>plan_trip</c> results that list some; otherwise null.</param>
public sealed record TravelLogEntry(string Tool, string Arguments, string Text, PerronTrips? Trips);

/// <summary>
/// The Perron results of one run: what the travel plan is checked against (AK-3.2, fact check AK-5.1).
/// Thread-safe.
/// </summary>
public sealed class TravelLog
{
    private readonly ConcurrentQueue<TravelLogEntry> entries = new();

    public IReadOnlyList<TravelLogEntry> Entries => [.. entries];

    /// <summary>Every connection of every plan_trip result, with its result.</summary>
    public IEnumerable<(PerronTrips Trips, PerronConnection Connection)> Connections =>
        Entries.Where(entry => entry.Trips is not null).SelectMany(entry => entry.Trips!.Connections.Select(connection => (entry.Trips!, connection)));

    public void Add(string tool, string arguments, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        entries.Enqueue(new TravelLogEntry(tool, arguments, text, tool == "plan_trip" ? PerronConnections.Parse(text) : null));
    }
}

/// <summary>Wraps a Perron tool and records its text result in the run's <see cref="TravelLog"/>; the model sees it unchanged.</summary>
public sealed class TravelLoggingTool(AIFunction inner, TravelLog log) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var result = await base.InvokeCoreAsync(arguments, cancellationToken);
        if (Text(result) is { } text)
        {
            log.Add(Name, JsonSerializer.Serialize(arguments.ToDictionary(pair => pair.Key, pair => pair.Value)), text);
        }

        return result;
    }

    /// <summary>The text of a Perron result as WeibelMcpTool returns it: a text content, or the serialized CallToolResult.</summary>
    private static string? Text(object? result) => result switch
    {
        TextContent content => content.Text,
        JsonElement { ValueKind: JsonValueKind.Object } element
            when !(element.TryGetProperty("isError", out var isError) && isError.ValueKind == JsonValueKind.True)
                && element.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array =>
            string.Join("\n", content.EnumerateArray()
                .Where(block => block.TryGetProperty("type", out var type) && type.GetString() == "text")
                .Select(block => block.GetProperty("text").GetString())),
        _ => null,
    };
}
