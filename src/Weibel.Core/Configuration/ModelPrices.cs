using System.Globalization;

using Microsoft.Extensions.AI;

namespace Weibel.Core.Configuration;

/// <summary>Price of a model in USD per million tokens.</summary>
public sealed record ModelPrice(decimal Input, decimal Output, decimal CacheRead, decimal CacheWrite)
{
    /// <summary>
    /// Cost of one call. <see cref="UsageDetails.InputTokenCount"/> includes cached tokens (Microsoft.Extensions.AI);
    /// cache reads are <see cref="UsageDetails.CachedInputTokenCount"/>, cache writes the additional count
    /// <c>CacheCreationInputTokens</c> as the Anthropic adapter reports it.
    /// </summary>
    public decimal Cost(UsageDetails? usage)
    {
        if (usage is null)
        {
            return 0m;
        }

        var cacheRead = usage.CachedInputTokenCount ?? 0;
        var cacheWrite = usage.AdditionalCounts?.GetValueOrDefault(ModelPrices.CacheWriteCount) ?? 0;
        var input = Math.Max(0, (usage.InputTokenCount ?? 0) - cacheRead - cacheWrite);
        var output = usage.OutputTokenCount ?? 0;
        return ((input * Input) + (output * Output) + (cacheRead * CacheRead) + (cacheWrite * CacheWrite)) / 1_000_000m;
    }
}

/// <summary>Prices per model (plan.md, section 6): built-in list prices, overridable with WEIBEL_MODEL_PRICES.</summary>
public sealed class ModelPrices
{
    public const string CacheWriteCount = "CacheCreationInputTokens";

    /// <summary>List prices from the Claude API documentation, as of 2026-12 (cache writes: 5-minute cache, 1.25 × input).</summary>
    public static readonly IReadOnlyDictionary<string, ModelPrice> Defaults = new Dictionary<string, ModelPrice>(StringComparer.Ordinal)
    {
        ["claude-sonnet-5-5"] = new(2m, 10m, 0.10m, 2.50m),
        ["claude-opus-5-5"] = new(4m, 20m, 0.20m, 5m),
        ["claude-haiku-5-5"] = new(0.10m, 0.50m, 0.01m, 0.125m),
    };

    private readonly Dictionary<string, ModelPrice> prices;

    public ModelPrices(IReadOnlyDictionary<string, ModelPrice> prices) => this.prices = new(prices, StringComparer.Ordinal);

    public IReadOnlyDictionary<string, ModelPrice> All => prices;

    public bool TryGet(string model, out ModelPrice price) => prices.TryGetValue(model, out price!);

    /// <exception cref="KeyNotFoundException">No price for the model (prevented by validation for configured models).</exception>
    public decimal Cost(string model, UsageDetails? usage) =>
        TryGet(model, out var price) ? price.Cost(usage) : throw new KeyNotFoundException($"Kein Preis für {model}.");

    /// <summary>The defaults with the overrides of WEIBEL_MODEL_PRICES; errors are collected in <paramref name="errors"/>.</summary>
    public static ModelPrices Parse(string? overrides, ICollection<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        var result = new Dictionary<string, ModelPrice>(Defaults, StringComparer.Ordinal);
        foreach (var entry in (overrides ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = entry.Split('=', 2, StringSplitOptions.TrimEntries);
            var numbers = parts.Length == 2 ? parts[1].Split(',', StringSplitOptions.TrimEntries) : [];
            var values = numbers.Select(number => decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : (decimal?)null).ToList();
            if (parts.Length != 2 || parts[0].Length == 0 || values.Count is not (2 or 4) || values.Any(value => value is null))
            {
                errors.Add($"WEIBEL_MODEL_PRICES: '{entry}' hat nicht das Format modell=input,output[,cache_read,cache_write] (USD pro Million Tokens).");
                continue;
            }

            var input = values[0]!.Value;
            result[parts[0]] = values.Count == 4
                ? new ModelPrice(input, values[1]!.Value, values[2]!.Value, values[3]!.Value)
                : new ModelPrice(input, values[1]!.Value, input * 0.1m, input * 1.25m);
        }

        return new ModelPrices(result);
    }
}
