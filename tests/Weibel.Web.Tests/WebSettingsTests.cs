using Weibel.Core;
using Weibel.Tests.Shared;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>Configuration of the web UI with the loopback rule of AK-5.1.</summary>
public class WebSettingsTests
{
    [Theory]
    [InlineData("http://127.0.0.1:18080")]
    [InlineData("http://localhost:18080")]
    [InlineData("http://[::1]:18080")]
    [InlineData("http://127.0.0.1:18080;http://[::1]:18080")]
    public void Loopback_addresses_are_allowed(string urls) =>
        Assert.Empty(LoopbackGuard.Check(new WebOptions { Urls = urls }.UrlList, inContainer: false));

    [Theory]
    [InlineData("http://0.0.0.0:18080")]
    [InlineData("http://+:18080")]
    [InlineData("http://*:18080")]
    [InlineData("http://192.168.1.20:18080")]
    [InlineData("http://weibel.example:18080")]
    public void Other_addresses_stop_the_start_outside_a_container(string url)
    {
        var error = Assert.Single(LoopbackGuard.Check([url], inContainer: false));

        Assert.Equal($"WEIBEL_WEB_URLS: «{url}» ist keine Loopback-Adresse; ausserhalb eines Containers lauscht die Web-UI nur auf 127.0.0.1.", error);
        Assert.Empty(LoopbackGuard.Check([url], inContainer: true));
    }

    [Fact]
    public void An_address_that_is_no_http_url_is_named()
    {
        Assert.Equal(["WEIBEL_WEB_URLS: «ftp://127.0.0.1» ist keine gültige HTTP-Adresse."], LoopbackGuard.Check(["ftp://127.0.0.1"], inContainer: true));
    }

    [Fact]
    public void Defaults_listen_on_loopback_with_one_active_run()
    {
        var settings = WebSettings.Load(TestConfiguration.From(new Dictionary<string, string?>()), inContainer: false);

        Assert.Equal(["http://127.0.0.1:18080"], settings.Web.UrlList);
        Assert.Equal(1, settings.Web.MaxActiveRuns);
        Assert.Equal("http://127.0.0.1:18888", settings.Web.TraceUiUrl);
    }

    [Fact]
    public void All_errors_are_reported_at_once_with_those_of_a_run()
    {
        var configuration = TestConfiguration.From(new Dictionary<string, string?>
        {
            ["WEIBEL_WEB_URLS"] = "http://0.0.0.0:18080",
            ["WEIBEL_WEB_MAX_ACTIVE_RUNS"] = "0",
            ["WEIBEL_TRACE_UI_URL"] = "dashboard",
            ["WEIBEL_BUDGET_MAX_LLM_CALLS"] = "0",
        });

        var exception = Assert.Throws<WeibelConfigurationException>(() => WebSettings.Load(configuration, inContainer: false));

        var lines = exception.Message.Split(Environment.NewLine);
        Assert.Contains("WEIBEL_WEB_MAX_ACTIVE_RUNS muss eine Zahl von 1 bis 5 sein.", lines);
        Assert.Contains("WEIBEL_TRACE_UI_URL ist keine gültige HTTP-URL.", lines);
        Assert.Contains(lines, line => line.StartsWith("WEIBEL_BUDGET_MAX_LLM_CALLS", StringComparison.Ordinal));
    }

    [Fact]
    public void The_loopback_rule_is_checked_with_the_other_settings()
    {
        var configuration = TestConfiguration.From(new Dictionary<string, string?> { ["WEIBEL_WEB_URLS"] = "http://0.0.0.0:18080" });

        var exception = Assert.Throws<WeibelConfigurationException>(() => WebSettings.Load(configuration, inContainer: false));

        Assert.Contains("keine Loopback-Adresse", exception.Message, StringComparison.Ordinal);
        Assert.Equal(["http://0.0.0.0:18080"], WebSettings.Load(configuration, inContainer: true).Web.UrlList);
    }

    [Fact]
    public void Text_where_a_number_is_expected_is_named()
    {
        var configuration = TestConfiguration.From(new Dictionary<string, string?> { ["WEIBEL_WEB_MAX_ACTIVE_RUNS"] = "zwei" });

        var exception = Assert.Throws<WeibelConfigurationException>(() => WebSettings.Load(configuration, inContainer: false));

        Assert.Equal("WEIBEL_WEB_MAX_ACTIVE_RUNS muss eine Zahl von 1 bis 5 sein.", exception.Message);
    }

    [Theory]
    [InlineData(null, null, WebAuthMode.Accounts)]
    [InlineData(null, "true", WebAuthMode.Local)]
    [InlineData("", "true", WebAuthMode.Local)]
    [InlineData("accounts", "true", WebAuthMode.Accounts)]
    [InlineData("local", null, WebAuthMode.Local)]
    [InlineData(" Accounts ", null, WebAuthMode.Accounts)]
    public void The_mode_comes_from_the_variable_else_from_the_defaults_of_dotnet_run(string? value, string? localDefaults, WebAuthMode expected)
    {
        // AK-7.2: dotnet run sets WEIBEL_WEB_LOCAL_DEFAULTS and starts in local; the container in accounts; the variable wins.
        var configuration = TestConfiguration.From(new Dictionary<string, string?> { [WebAuth.Variable] = value, [LocalDefaults.Flag] = localDefaults });

        Assert.Equal(expected, WebSettings.Load(configuration, inContainer: false).Auth);
        Assert.Equal(expected, WebAuth.Of(configuration));
    }

    [Fact]
    public void An_unknown_mode_stops_the_start()
    {
        var configuration = TestConfiguration.From(new Dictionary<string, string?> { [WebAuth.Variable] = "keine" });

        var exception = Assert.Throws<WeibelConfigurationException>(() => WebSettings.Load(configuration, inContainer: false));

        Assert.Equal("WEIBEL_WEB_AUTH: «keine» ist keine Betriebsart; erlaubt sind local und accounts.", exception.Message);
    }

    [Theory]
    [InlineData("http://0.0.0.0:8080")]
    [InlineData("http://+:8080")]
    [InlineData("http://192.168.1.20:8080")]
    public void Without_sign_in_only_loopback_also_in_a_container(string url)
    {
        // AK-7.1: in a container local would be reachable from the Compose network without sign-in.
        var local = TestConfiguration.From(new Dictionary<string, string?> { [WebAuth.Variable] = "local", ["WEIBEL_WEB_URLS"] = url });

        var exception = Assert.Throws<WeibelConfigurationException>(() => WebSettings.Load(local, inContainer: true));

        Assert.Equal($"WEIBEL_WEB_AUTH=local ist nur an 127.0.0.1 erlaubt, nicht an «{url}»; mit Anmeldung: WEIBEL_WEB_AUTH=accounts.", exception.Message);
        var accounts = TestConfiguration.From(new Dictionary<string, string?> { [WebAuth.Variable] = "accounts", ["WEIBEL_WEB_URLS"] = url });
        Assert.Equal(WebAuthMode.Accounts, WebSettings.Load(accounts, inContainer: true).Auth);
    }

    [Fact]
    public void Without_sign_in_outside_a_container_the_loopback_rule_names_the_address_once()
    {
        var configuration = TestConfiguration.From(new Dictionary<string, string?> { [WebAuth.Variable] = "local", ["WEIBEL_WEB_URLS"] = "http://0.0.0.0:18080" });

        var exception = Assert.Throws<WeibelConfigurationException>(() => WebSettings.Load(configuration, inContainer: false));

        Assert.Single(exception.Message.Split(Environment.NewLine));
        Assert.Contains("keine Loopback-Adresse", exception.Message, StringComparison.Ordinal);
        Assert.Equal(WebAuthMode.Local, WebSettings.Load(TestConfiguration.From(new Dictionary<string, string?> { [WebAuth.Variable] = "local" }), inContainer: true).Auth);
    }
}
