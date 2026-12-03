using Microsoft.Extensions.AI;

using Weibel.Core.Configuration;

namespace Weibel.Core.Tests.Configuration;

/// <summary>Prices per model (task 1.3): built-in list prices, overrides, cost of a call.</summary>
public class ModelPricesTests
{
    private static ModelPrices Parse(string? overrides, List<string>? errors = null) => ModelPrices.Parse(overrides, errors ?? []);

    [Fact]
    public void Knows_the_models_of_plan_md()
    {
        var prices = Parse(null);

        Assert.Equal(new ModelPrice(2m, 10m, 0.10m, 2.50m), prices.All["claude-sonnet-5-5"]);
        Assert.Equal(new ModelPrice(4m, 20m, 0.20m, 5m), prices.All["claude-opus-5-5"]);
        Assert.True(prices.TryGet("claude-haiku-5-5", out _));
    }

    [Fact]
    public void Cost_is_tokens_times_price()
    {
        var usage = new UsageDetails { InputTokenCount = 10_000, OutputTokenCount = 2_000 };

        // Sonnet 5.5: 10k × 2 USD/M + 2k × 10 USD/M = 0.02 + 0.02
        Assert.Equal(0.04m, Parse(null).Cost("claude-sonnet-5-5", usage));
    }

    [Fact]
    public void Cached_input_is_charged_at_the_cache_prices()
    {
        var usage = new UsageDetails
        {
            InputTokenCount = 100_000,
            CachedInputTokenCount = 60_000,
            OutputTokenCount = 0,
            AdditionalCounts = new() { [ModelPrices.CacheWriteCount] = 20_000 },
        };

        // 20k uncached × 2 + 60k read × 0.10 + 20k written × 2.50, per million
        Assert.Equal(0.04m + 0.006m + 0.05m, Parse(null).Cost("claude-sonnet-5-5", usage));
    }

    [Fact]
    public void Missing_usage_costs_nothing()
    {
        Assert.Equal(0m, Parse(null).Cost("claude-sonnet-5-5", null));
    }

    [Fact]
    public void Overrides_replace_and_add_prices()
    {
        var prices = Parse(" claude-sonnet-5-5=3,15,0.3,3.75 ; claude-neu-6=1,5 ");

        Assert.Equal(new ModelPrice(3m, 15m, 0.3m, 3.75m), prices.All["claude-sonnet-5-5"]);
        Assert.Equal(new ModelPrice(1m, 5m, 0.1m, 1.25m), prices.All["claude-neu-6"]);
        Assert.Equal(new ModelPrice(4m, 20m, 0.20m, 5m), prices.All["claude-opus-5-5"]);
    }

    [Theory]
    [InlineData("claude-sonnet-5-5")]
    [InlineData("claude-sonnet-5-5=2")]
    [InlineData("claude-sonnet-5-5=2,10,1")]
    [InlineData("=2,10")]
    [InlineData("claude-sonnet-5-5=2,zehn")]
    [InlineData("claude-sonnet-5-5=-2,10")]
    public void Malformed_overrides_are_reported(string entry)
    {
        var errors = new List<string>();

        Parse(entry, errors);

        Assert.StartsWith($"WEIBEL_MODEL_PRICES: '{entry}' hat nicht das Format", Assert.Single(errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_model_has_no_price()
    {
        Assert.Throws<KeyNotFoundException>(() => Parse(null).Cost("gpt-5", new UsageDetails()));
    }
}
