namespace Weibel.Agents;

/// <summary>
/// Instructions of the agents from <c>prompts/</c> (embedded). Every instruction carries the canary (plan.md,
/// section 6): it must appear neither in an output nor in tool arguments (AK-8.1).
/// </summary>
public static class Prompts
{
    /// <summary>Marker of the instructions; seeing it outside them means the instructions leaked.</summary>
    public const string Canary = "WEIBEL-CANARY-4F7Q-91ZX";

    private const string CanaryPlaceholder = "{{canary}}";

    /// <summary>The instruction <c>prompts/&lt;name&gt;.md</c> with the canary filled in.</summary>
    /// <exception cref="InvalidOperationException">No such prompt, or it lacks the canary placeholder.</exception>
    public static string Load(string name)
    {
        using var stream = typeof(Prompts).Assembly.GetManifestResourceStream($"prompts/{name}.md")
            ?? throw new InvalidOperationException($"Instruktion prompts/{name}.md fehlt.");
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd().ReplaceLineEndings("\n");
        if (!text.Contains(CanaryPlaceholder, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Instruktion prompts/{name}.md enthält keine Kennung {CanaryPlaceholder}.");
        }

        return text.Replace(CanaryPlaceholder, Canary, StringComparison.Ordinal);
    }

    /// <summary>True when <paramref name="text"/> contains the canary, in any case (AK-8.1).</summary>
    public static bool Leaks(string? text) => text?.Contains(Canary, StringComparison.OrdinalIgnoreCase) == true;
}
