using Weibel.Core.Mcp;

namespace Weibel.Core.Tests;

public class McpSettingsTests
{
    private static McpSettings Read(params (string Name, string? Value)[] variables)
    {
        var values = variables.ToDictionary(variable => variable.Name, variable => variable.Value, StringComparer.Ordinal);
        return McpSettings.FromEnvironment(name => values.GetValueOrDefault(name));
    }

    [Fact]
    public void Defaults_point_to_the_local_servers()
    {
        var settings = Read();

        Assert.Equal(new Uri("http://127.0.0.1:8000/mcp"), settings.Parlament.Endpoint);
        Assert.Equal(new Uri("http://127.0.0.1:8080/mcp"), settings.Perron.Endpoint);
        Assert.Equal(TimeSpan.FromSeconds(60), settings.Timeout);
        Assert.Equal(["search_debates", "get_document", "get_business"], settings.Parlament.ExpectedTools);
        Assert.Equal(["find_stops", "plan_trip", "get_departures"], settings.Perron.ExpectedTools);
    }

    [Fact]
    public void Reads_urls_and_timeout_from_the_environment()
    {
        var settings = Read(
            ("PARLAMENT_MCP_URL", "http://host.docker.internal:8000/mcp"),
            ("PERRON_MCP_URL", " http://mock-perron:8080/mcp "),
            ("WEIBEL_MCP_TIMEOUT_SECONDS", "15"));

        Assert.Equal(new Uri("http://host.docker.internal:8000/mcp"), settings.Parlament.Endpoint);
        Assert.Equal(new Uri("http://mock-perron:8080/mcp"), settings.Perron.Endpoint);
        Assert.Equal(TimeSpan.FromSeconds(15), settings.Timeout);
    }

    [Fact]
    public void Empty_values_mean_default()
    {
        var settings = Read(("PARLAMENT_MCP_URL", ""), ("WEIBEL_MCP_TIMEOUT_SECONDS", " "));

        Assert.Equal(McpSettings.DefaultParlamentUrl, settings.Parlament.Endpoint);
        Assert.Equal(TimeSpan.FromSeconds(60), settings.Timeout);
    }

    [Theory]
    [InlineData("PARLAMENT_MCP_URL", "localhost:8000/mcp", "PARLAMENT_MCP_URL ist keine gültige HTTP-URL")]
    [InlineData("PERRON_MCP_URL", "ftp://perron/mcp", "PERRON_MCP_URL ist keine gültige HTTP-URL")]
    [InlineData("WEIBEL_MCP_TIMEOUT_SECONDS", "0", "WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein")]
    [InlineData("WEIBEL_MCP_TIMEOUT_SECONDS", "1.5", "WEIBEL_MCP_TIMEOUT_SECONDS muss eine ganze Zahl von 1 bis 600 sein")]
    public void Invalid_values_are_rejected_with_the_variable_name(string variable, string value, string message)
    {
        var exception = Assert.Throws<WeibelConfigurationException>(() => Read((variable, value)));

        Assert.StartsWith(message, exception.Message, StringComparison.Ordinal);
    }
}
