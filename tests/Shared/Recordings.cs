using System.Text.Json;
using System.Text.Json.Nodes;

using ModelContextProtocol.Protocol;

using Weibel.Core.Mcp.Fixtures;

namespace Weibel.Tests.Shared;

/// <summary>Recorded calls in the format of the real servers, for replay tests.</summary>
internal static class Recordings
{
    public static RecordedCall Call(string tool, JsonObject arguments, CallToolResult result) =>
        new() { Tool = tool, Arguments = arguments, Result = result };

    public static CallToolResult Structured(JsonObject content) => new()
    {
        StructuredContent = JsonSerializer.SerializeToElement(content),
        Content = [new TextContentBlock { Text = content.ToJsonString() }],
    };

    public static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    public static JsonObject Hit(string key, string council, string date, string speaker, string group, string text, string language = "de") => new()
    {
        ["source_key"] = key,
        ["language"] = language,
        ["source_type"] = "transcript",
        ["title"] = "Votum",
        ["speaker_name"] = speaker,
        ["speaker_function"] = "Mitglied",
        ["parl_group"] = group,
        ["canton"] = "BE",
        ["council"] = council,
        ["date"] = date,
        ["business_numbers"] = new JsonArray("23.055"),
        ["section"] = "Votum",
        ["text"] = text,
        ["url"] = $"https://example.invalid/{key}",
        ["rank"] = 1,
        ["similarity"] = 0.8,
    };

    /// <summary>A recorded search_debates call whose hits form the fixture corpus.</summary>
    public static RecordedCall Search(string query, params JsonObject[] hits) => Call(
        "search_debates",
        new JsonObject { ["query"] = query },
        Structured(new JsonObject
        {
            ["hits"] = new JsonArray([.. hits]),
            ["coverage"] = new JsonObject { ["first"] = "1999-12-06", ["last"] = "2026-10-02", ["partial"] = false },
            ["out_of_range"] = false,
        }));

    public static string TextOf(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    public static JsonObject StructuredOf(CallToolResult result) => JsonNode.Parse(result.StructuredContent!.Value.GetRawText())!.AsObject();
}
