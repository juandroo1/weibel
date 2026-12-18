namespace Weibel.Web.Accounts;

/// <summary>The models a person can choose (spec 004, US-4); a key must give access to all three (AK-3.2).</summary>
public static class WeibelModels
{
    public const string Haiku = "claude-haiku-5-5";
    public const string Sonnet = WeibelUser.DefaultModel;
    public const string Opus = "claude-opus-5-5";

    public static IReadOnlyList<string> Selectable { get; } = [Haiku, Sonnet, Opus];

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
