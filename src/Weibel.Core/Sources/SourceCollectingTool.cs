using System.Globalization;
using System.Text.Json;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Sources;

/// <summary>
/// Wraps a Parlament tool and records every source whose text is in its result in the run's
/// <see cref="SourceRegistry"/>. The model receives the result unchanged.
/// </summary>
public sealed class SourceCollectingTool(AIFunction inner, SourceRegistry registry) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var result = await base.InvokeCoreAsync(arguments, cancellationToken);
        if (StructuredContent(result) is { } content)
        {
            Collect(Name, content, registry);
        }

        return result;
    }

    /// <summary>Reads the sources and the coverage from the structured result of a Parlament tool.</summary>
    public static void Collect(string tool, JsonElement content, SourceRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        if (content.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        switch (tool)
        {
            case "search_debates" when content.TryGetProperty("hits", out var hits) && hits.ValueKind == JsonValueKind.Array:
                foreach (var hit in hits.EnumerateArray())
                {
                    AddSource(hit, registry);
                }

                break;
            case "get_document":
                AddSource(content, registry);
                break;
            case "get_business" when content.TryGetProperty("business", out var business) && business.ValueKind == JsonValueKind.Object:
                AddSource(business, registry, sourceType: "business");
                break;
        }

        if (content.TryGetProperty("coverage", out var coverage) && coverage.ValueKind == JsonValueKind.Object)
        {
            registry.AddCoverage(new Coverage(Date(coverage, "first"), Date(coverage, "last"), coverage.TryGetProperty("partial", out var partial) && partial.ValueKind == JsonValueKind.True));
        }
    }

    private static void AddSource(JsonElement item, SourceRegistry registry, string? sourceType = null)
    {
        var key = String(item, "source_key");
        var language = String(item, "language");
        var text = String(item, "text");
        if (key is null || language is null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        registry.Add(new RetrievedSource(
            new SourceId(key, language),
            String(item, "source_type") ?? sourceType ?? key.Split(':')[0],
            String(item, "title"),
            String(item, "speaker_name"),
            String(item, "parl_group"),
            String(item, "council"),
            Date(item, "date") ?? Date(item, "submission_date"),
            item.TryGetProperty("business_numbers", out var numbers) && numbers.ValueKind == JsonValueKind.Array
                ? [.. numbers.EnumerateArray().Select(number => number.GetString()).OfType<string>()]
                : String(item, "business_number") is { } single ? [single] : [],
            String(item, "url"),
            [text],
            String(item, "speaker_function")));
    }

    /// <summary>The structured content of an MCP result as WeibelMcpTool returns it (the serialized CallToolResult).</summary>
    private static JsonElement? StructuredContent(object? result)
    {
        if (result is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (element.TryGetProperty("isError", out var isError) && isError.ValueKind == JsonValueKind.True)
        {
            return null;
        }

        return element.TryGetProperty("structuredContent", out var structured) && structured.ValueKind == JsonValueKind.Object ? structured : null;
    }

    private static string? String(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateOnly? Date(JsonElement item, string name) =>
        String(item, name) is { Length: >= 10 } text && DateOnly.TryParseExact(text.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
