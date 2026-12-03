using System.Globalization;

namespace Weibel.Core.Mcp;

/// <summary>An MCP server Weibel depends on, with the tools it must offer (plan.md, section 3).</summary>
public sealed record McpServerDefinition(string Id, string DisplayName, Uri Endpoint, IReadOnlyList<string> ExpectedTools);

/// <summary>
/// Endpoints and timeout of the two MCP servers, read from environment variables (plan.md, section 7).
/// Without a value the local defaults apply (servers on the host, Weibel without Docker).
/// </summary>
/// <param name="RecordDirectory">WEIBEL_RECORD_DIR: record tools/list and every tool call as fixtures; null = off.</param>
public sealed record McpSettings(McpServerDefinition Parlament, McpServerDefinition Perron, TimeSpan Timeout, string? RecordDirectory = null)
{
    public const string ParlamentUrlVariable = "PARLAMENT_MCP_URL";
    public const string PerronUrlVariable = "PERRON_MCP_URL";
    public const string TimeoutVariable = "WEIBEL_MCP_TIMEOUT_SECONDS";
    public const string RecordDirectoryVariable = "WEIBEL_RECORD_DIR";

    public static readonly Uri DefaultParlamentUrl = new("http://127.0.0.1:8000/mcp");
    public static readonly Uri DefaultPerronUrl = new("http://127.0.0.1:8080/mcp");
    public const int DefaultTimeoutSeconds = 60;

    public static readonly IReadOnlyList<string> ParlamentTools = ["search_debates", "get_document", "get_business"];
    public static readonly IReadOnlyList<string> PerronTools = ["find_stops", "plan_trip", "get_departures"];

    public IReadOnlyList<McpServerDefinition> Servers => [Parlament, Perron];

    /// <exception cref="WeibelConfigurationException">A URL or the timeout is invalid.</exception>
    public static McpSettings FromEnvironment(Func<string, string?> getVariable)
    {
        ArgumentNullException.ThrowIfNull(getVariable);

        return new McpSettings(
            new McpServerDefinition("parlament", "Parlament-RAG", ReadUrl(getVariable, ParlamentUrlVariable, DefaultParlamentUrl), ParlamentTools),
            new McpServerDefinition("perron", "Perron", ReadUrl(getVariable, PerronUrlVariable, DefaultPerronUrl), PerronTools),
            TimeSpan.FromSeconds(ReadTimeoutSeconds(getVariable)),
            getVariable(RecordDirectoryVariable) is { } directory && !string.IsNullOrWhiteSpace(directory) ? directory.Trim() : null);
    }

    private static Uri ReadUrl(Func<string, string?> getVariable, string variable, Uri defaultUrl)
    {
        var value = getVariable(variable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultUrl;
        }

        if (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
        {
            return url;
        }

        throw new WeibelConfigurationException($"{variable} ist keine gültige HTTP-URL: '{value}'.");
    }

    private static int ReadTimeoutSeconds(Func<string, string?> getVariable)
    {
        var value = getVariable(TimeoutVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultTimeoutSeconds;
        }

        if (int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 1 and <= 600)
        {
            return seconds;
        }

        throw new WeibelConfigurationException($"{TimeoutVariable} muss eine ganze Zahl von 1 bis 600 sein: '{value}'.");
    }
}
