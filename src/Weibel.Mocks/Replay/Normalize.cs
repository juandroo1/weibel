using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Weibel.Mocks.Replay;

/// <summary>Text and argument normalization for matching (case, umlauts, accents, punctuation).</summary>
public static class Normalize
{
    public static string Text(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        // Accents are dropped (ü → u) and the spelled-out umlauts collapsed too (ue → u), so «Zürich», «Zuerich» and
        // «Zurich» are the same; both sides of a comparison are normalized alike.
        var lower = value.ToLowerInvariant().Replace("ß", "ss", StringComparison.Ordinal);
        var builder = new StringBuilder(lower.Length);
        var space = false;
        foreach (var character in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                space = false;
            }
            else if (!space && builder.Length > 0)
            {
                builder.Append(' ');
                space = true;
            }
        }

        return builder.ToString().TrimEnd()
            .Replace("ae", "a", StringComparison.Ordinal).Replace("oe", "o", StringComparison.Ordinal).Replace("ue", "u", StringComparison.Ordinal);
    }

    /// <summary>Arguments with sorted keys, without nulls, with normalized strings (also inside arrays).</summary>
    public static JsonObject Arguments(JsonObject arguments) =>
        new(arguments.Where(property => property.Value is not null).OrderBy(property => property.Key, StringComparer.Ordinal)
            .Select(property => KeyValuePair.Create(property.Key, Value(property.Value!))));

    public static string? String(JsonObject arguments, string name) =>
        arguments[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    public static int? Int(JsonObject arguments, string name) =>
        arguments[name] is JsonValue value && value.TryGetValue(out int number) ? number : null;

    private static JsonNode? Value(JsonNode node) => node switch
    {
        JsonValue value when value.TryGetValue(out string? text) => JsonValue.Create(Text(text)),
        JsonArray array => new JsonArray([.. array.Where(item => item is not null).Select(item => Value(item!))]),
        JsonObject inner => Arguments(inner),
        _ => node.DeepClone(),
    };
}
