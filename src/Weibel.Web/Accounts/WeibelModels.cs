namespace Weibel.Web.Accounts;

/// <summary>The models a person can choose (spec 004, US-4); a key must give access to all three (AK-3.2).</summary>
public static class WeibelModels
{
    public const string Haiku = "claude-haiku-5-5";
    public const string Sonnet = WeibelUser.DefaultModel;
    public const string Opus = "claude-opus-5-5";

    public static IReadOnlyList<string> Selectable { get; } = [Haiku, Sonnet, Opus];

    /// <summary>Lowest cost limit per briefing a person can set (plan.md, section 5).</summary>
    public const decimal LowestCostUsd = 0.10m;

    /// <summary>Opus 5.5 needs at least this cost limit (decision of task 0.1).</summary>
    public const decimal OpusMinimumCostUsd = 3.00m;

    /// <summary>Quality and typical cost of a briefing (AK-4.2, from docs/modellvergleich-004.md).</summary>
    public static string Description(string model) => model switch
    {
        Haiku => "Sehr günstig, etwa 0.05 USD pro Briefing. Belegt etwas weniger genau als Sonnet und ist nicht schneller. Gut für einen ersten Überblick.",
        Opus => "Am gründlichsten, aber teuer und langsam: etwa 2 USD pro Briefing und doppelt so lange wie Sonnet. Braucht ein Kostenlimit von mindestens 3 USD.",
        _ => "Empfohlen. Etwa 0.70 USD pro Briefing, genau belegt und am schnellsten.",
    };

    public static decimal MinimumCostUsd(string model) => model == Opus ? OpusMinimumCostUsd : LowestCostUsd;

    /// <summary>A value of the database that is not one of the three falls back to Sonnet 5.5.</summary>
    public static string Normalize(string? model) => Selectable.Contains(model) ? model! : Sonnet;

    /// <summary>The name a person reads, e.g. «Sonnet 5.5».</summary>
    public static string DisplayName(string model) => model switch
    {
        Haiku => "Haiku 5.5",
        Sonnet => "Sonnet 5.5",
        Opus => "Opus 5.5",
        _ => model,
    };

    /// <summary>Whether a model of the list of Anthropic is the given one (also with a date at the end).</summary>
    public static bool Matches(string listed, string model) =>
        string.Equals(listed, model, StringComparison.Ordinal) || listed.StartsWith(model + "-", StringComparison.Ordinal);
}
