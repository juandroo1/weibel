using System.ComponentModel.DataAnnotations;

using Microsoft.Extensions.Options;

using Weibel.Core;
using Weibel.Core.Configuration;

namespace Weibel.Web.Hosting;

/// <summary>Settings of the web UI (plan.md of spec 002, section 5), in addition to those of a run.</summary>
public sealed class WebOptions
{
    /// <summary>Addresses to listen on, separated by <c>;</c>; outside a container only loopback (AK-5.1).</summary>
    [ConfigurationKeyName("WEIBEL_WEB_URLS")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_WEB_URLS darf nicht leer sein.")]
    public string Urls { get; set; } = "http://127.0.0.1:18080";

    /// <summary>
    /// Operating mode <c>local</c> or <c>accounts</c> (spec 004, AK-7.2); read and validated by <see cref="WebAuth"/>,
    /// bound here so that it is documented with the other settings.
    /// </summary>
    [ConfigurationKeyName("WEIBEL_WEB_AUTH")]
    public string? Auth { get; set; }

    /// <summary>Runs that may work at the same time (AK-1.5).</summary>
    [ConfigurationKeyName("WEIBEL_WEB_MAX_ACTIVE_RUNS")]
    [Range(1, 5, ErrorMessage = "WEIBEL_WEB_MAX_ACTIVE_RUNS muss eine Zahl von 1 bis 5 sein.")]
    public int MaxActiveRuns { get; set; } = 1;

    /// <summary>Upper bound of the cost limit a person sets in the account (spec 004, AK-4.6).</summary>
    [ConfigurationKeyName("WEIBEL_WEB_MAX_COST_USD_LIMIT")]
    [Range(typeof(decimal), "0.10", "50", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "WEIBEL_WEB_MAX_COST_USD_LIMIT muss zwischen 0.10 und 50 liegen.")]
    public decimal MaxCostUsdLimit { get; set; } = 5.00m;

    /// <summary>Base of the trace links <c>…/traces/detail/&lt;trace-id&gt;</c> (AK-4.3).</summary>
    [ConfigurationKeyName("WEIBEL_TRACE_UI_URL")]
    [Required(AllowEmptyStrings = false, ErrorMessage = "WEIBEL_TRACE_UI_URL darf nicht leer sein.")]
    [HttpUrl(ErrorMessage = "WEIBEL_TRACE_UI_URL ist keine gültige HTTP-URL.")]
    public string TraceUiUrl { get; set; } = "http://127.0.0.1:18888";

    /// <summary>The addresses one by one.</summary>
    public IReadOnlyList<string> UrlList => [.. Urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}

/// <summary>Everything the web UI needs from the configuration, validated at once at start.</summary>
public sealed record WebSettings(WebOptions Web, WeibelConfiguration Weibel, WebAuthMode Auth)
{
    /// <exception cref="WeibelConfigurationException">One line per invalid setting, those of a run included.</exception>
    public static WebSettings Load(IConfiguration configuration, bool inContainer)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var errors = new List<string>();
        var auth = WebAuth.Resolve(configuration, out var authError);
        if (authError is not null)
        {
            errors.Add(authError);
        }

        WebOptions? web = null;
        try
        {
            using var provider = new ServiceCollection()
                .AddOptions<WebOptions>().Bind(Trimmed(configuration)).ValidateDataAnnotations().Services
                .BuildServiceProvider();
            web = provider.GetRequiredService<IOptions<WebOptions>>().Value;
            errors.AddRange(LoopbackGuard.Check(web.UrlList, inContainer));
            if (auth == WebAuthMode.Local && inContainer)
            {
                errors.AddRange(LoopbackGuard.CheckLocalMode(web.UrlList));
            }
        }
        catch (OptionsValidationException exception)
        {
            // "DataAnnotation validation failed for 'WebOptions' members: 'X' with the error: '<message>'." → the message.
            errors.AddRange(exception.Failures.Select(failure =>
                failure.IndexOf("'WEIBEL_", StringComparison.Ordinal) is var start and >= 0 ? failure[(start + 1)..].TrimEnd('.', '\'') + "." : failure));
        }
        catch (InvalidOperationException)
        {
            errors.Add("WEIBEL_WEB_MAX_ACTIVE_RUNS muss eine Zahl von 1 bis 5 sein.");
        }

        WeibelConfiguration? weibel = null;
        try
        {
            weibel = WeibelConfiguration.Load(configuration);
        }
        catch (WeibelConfigurationException exception)
        {
            errors.AddRange(exception.Message.Split(Environment.NewLine));
        }

        return errors.Count > 0 ? throw new WeibelConfigurationException(string.Join(Environment.NewLine, errors)) : new WebSettings(web!, weibel!, auth!.Value);
    }

    /// <summary>An empty value counts as not set, so the default applies (as with an empty line in .env).</summary>
    private static IConfiguration Trimmed(IConfiguration configuration) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(configuration.AsEnumerable()
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Value))
                .Select(entry => KeyValuePair.Create(entry.Key, entry.Value?.Trim())))
            .Build();
}
