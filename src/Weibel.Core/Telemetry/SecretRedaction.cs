using System.Diagnostics;
using System.Text.RegularExpressions;

using OpenTelemetry;

namespace Weibel.Core.Telemetry;

/// <summary>
/// Removes API keys of Anthropic from text (spec 004, plan.md, section 4; AK-3.5): a second safety for logs, spans
/// and error messages, in case a key ever ends up in one.
/// </summary>
public static partial class SecretRedaction
{
    public const string Replacement = "sk-ant-***";

    [GeneratedRegex("sk-ant-[A-Za-z0-9_-]{8,}")]
    private static partial Regex Key();

    public static bool Contains(string? text) => text is not null && Key().IsMatch(text);

    public static string? Redact(string? text) => Contains(text) ? Key().Replace(text!, Replacement) : text;
}

/// <summary>Filters every span before the export: tags, status description and name (<see cref="SecretRedaction"/>).</summary>
public sealed class SecretRedactionProcessor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data)
    {
        ArgumentNullException.ThrowIfNull(data);
        foreach (var (name, value) in data.TagObjects.ToList())
        {
            if (value is string text && SecretRedaction.Contains(text))
            {
                data.SetTag(name, SecretRedaction.Redact(text));
            }
        }

        if (SecretRedaction.Contains(data.StatusDescription))
        {
            data.SetStatus(data.Status, SecretRedaction.Redact(data.StatusDescription));
        }

        if (SecretRedaction.Contains(data.DisplayName))
        {
            data.DisplayName = SecretRedaction.Redact(data.DisplayName)!;
        }
    }
}
