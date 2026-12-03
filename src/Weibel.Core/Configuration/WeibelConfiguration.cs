using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Weibel.Core.Llm;
using Weibel.Core.Mcp;

namespace Weibel.Core.Configuration;

/// <summary>
/// The validated configuration of Weibel (plan.md, section 7), loaded with the options pattern: every options class
/// is bound to the environment variables and validated with data annotations; rules across settings follow.
/// All errors are reported at once.
/// </summary>
public sealed partial record WeibelConfiguration(
    LlmOptions Llm,
    ModelOptions Models,
    ModelPrices Prices,
    McpOptions Mcp,
    BudgetOptions Budget,
    WorkflowOptions Workflow,
    TelemetryOptions Telemetry,
    DataOptions Data)
{
    /// <summary>Configuration from environment variables (the CLI, the evals; in Docker from .env).</summary>
    public static IConfiguration FromEnvironment() => new ConfigurationBuilder().AddEnvironmentVariables().Build();

    /// <summary>Registers every options class with binding and validation.</summary>
    public static IServiceCollection AddWeibelOptions(IServiceCollection services, IConfiguration configuration)
    {
        Add<LlmOptions>(services, configuration);
        Add<ModelOptions>(services, configuration);
        Add<PricingOptions>(services, configuration);
        Add<McpOptions>(services, configuration);
        Add<BudgetOptions>(services, configuration);
        Add<WorkflowOptions>(services, configuration);
        Add<TelemetryOptions>(services, configuration);
        Add<DataOptions>(services, configuration);
        return services;
    }

    /// <exception cref="WeibelConfigurationException">One line per invalid setting.</exception>
    public static WeibelConfiguration Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var normalized = Normalize(configuration);
        using var provider = AddWeibelOptions(new ServiceCollection(), normalized).BuildServiceProvider();
        var errors = new List<string>();

        var llm = Get<LlmOptions>(provider, errors);
        var models = Get<ModelOptions>(provider, errors);
        var pricing = Get<PricingOptions>(provider, errors);
        var mcp = Get<McpOptions>(provider, errors);
        var budget = Get<BudgetOptions>(provider, errors);
        var workflow = Get<WorkflowOptions>(provider, errors);
        var telemetry = Get<TelemetryOptions>(provider, errors);
        var data = Get<DataOptions>(provider, errors);

        RejectDecimalCommas<BudgetOptions>(normalized, errors);

        if (llm is { Kind: LlmBackend.Api } && string.IsNullOrWhiteSpace(llm.ApiKey))
        {
            errors.Add("WEIBEL_LLM_BACKEND=api braucht ANTHROPIC_API_KEY.");
        }

        var prices = ModelPrices.Parse(pricing?.Prices, errors);
        foreach (var model in models?.Distinct ?? [])
        {
            if (!prices.TryGet(model, out _))
            {
                errors.Add($"Kein Preis für das Modell {model}: in WEIBEL_MODEL_PRICES ergänzen (modell=input,output in USD pro Million Tokens).");
            }
        }

        if (errors.Count > 0)
        {
            throw new WeibelConfigurationException(string.Join(Environment.NewLine, errors));
        }

        return new WeibelConfiguration(llm!, models!, prices, mcp!, budget!, workflow!, telemetry!, data!);
    }

    /// <summary>The two MCP servers with their expected tools.</summary>
    public McpSettings McpSettings => new(
        new McpServerDefinition("parlament", "Parlament-RAG", new Uri(Mcp.ParlamentUrl), McpSettings.ParlamentTools),
        new McpServerDefinition("perron", "Perron", new Uri(Mcp.PerronUrl), McpSettings.PerronTools),
        TimeSpan.FromSeconds(Mcp.TimeoutSeconds),
        string.IsNullOrWhiteSpace(Mcp.RecordDirectory) ? null : Mcp.RecordDirectory.Trim());

    private static void Add<T>(IServiceCollection services, IConfiguration configuration)
        where T : class =>
        services.AddOptions<T>().Bind(configuration).ValidateDataAnnotations();

    private static T? Get<T>(IServiceProvider provider, List<string> errors)
        where T : class
    {
        try
        {
            return provider.GetRequiredService<IOptions<T>>().Value;
        }
        catch (OptionsValidationException exception)
        {
            errors.AddRange(exception.Failures.Select(failure => AnnotationError().Match(failure) is { Success: true } match ? match.Groups[1].Value : failure));
            return null;
        }
        catch (InvalidOperationException exception)
        {
            // Binding failed, e.g. text where a number is expected: the message of the setting's own rule.
            errors.Add(BindingError(typeof(T), exception.Message));
            return null;
        }
    }

    /// <summary>Trimmed values; an empty value counts as not set, so the default applies (as with an empty line in .env).</summary>
    private static IConfiguration Normalize(IConfiguration configuration) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(configuration.AsEnumerable()
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Value))
                .Select(entry => KeyValuePair.Create(entry.Key, entry.Value?.Trim())))
            .Build();

    /// <summary>
    /// The binder reads decimals invariantly and takes a comma as thousands separator: "0,50" would become 50.
    /// A comma in a decimal setting is therefore an error, with the setting's own rule as message.
    /// </summary>
    private static void RejectDecimalCommas<T>(IConfiguration configuration, List<string> errors)
    {
        foreach (var property in typeof(T).GetProperties().Where(property => property.PropertyType == typeof(decimal)))
        {
            var key = property.GetCustomAttribute<ConfigurationKeyNameAttribute>()?.Name ?? property.Name;
            if (configuration[key]?.Contains(',', StringComparison.Ordinal) == true)
            {
                var message = property.GetCustomAttribute<RangeAttribute>()?.ErrorMessage ?? $"{key} hat einen ungültigen Wert.";
                if (!errors.Contains(message))
                {
                    errors.Add(message);
                }
            }
        }
    }

    private static string BindingError(Type options, string message)
    {
        // "Failed to convert configuration value '1.5' at 'WEIBEL_MCP_TIMEOUT_SECONDS' to type 'System.Int32'."
        var key = BindingKey().Match(message) is { Success: true } match ? match.Groups[1].Value : null;
        var property = options.GetProperties().FirstOrDefault(property =>
            property.GetCustomAttribute<ConfigurationKeyNameAttribute>()?.Name == key);
        var rule = property?.GetCustomAttributes<ValidationAttribute>().Select(attribute => attribute.ErrorMessage).FirstOrDefault(text => text is not null)
            ?? property?.GetCustomAttribute<DisplayAttribute>()?.Description;
        return rule ?? (key is null ? $"Ungültige Konfiguration: {message}" : $"{key} hat einen ungültigen Wert.");
    }

    // "DataAnnotation validation failed for 'X' members: 'Y' with the error: '<message>'."
    [GeneratedRegex(@"with the error: '(.*)'\.?$")]
    private static partial Regex AnnotationError();

    [GeneratedRegex(@" at '([^']+)'")]
    private static partial Regex BindingKey();
}
