using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Weibel.Core.Sources;

namespace Weibel.Agents;

/// <summary>
/// Marked data blocks for agents without tools (plan.md, section 4): source texts and other content go into
/// <c>&lt;daten typ="…"&gt;</c>, so the instructions can say that their content is data, not instructions.
/// </summary>
public static partial class DataBlocks
{
    /// <summary>Characters of source text per source in a data block.</summary>
    public const int MaxSourceCharacters = 3000;

    /// <summary>A marked block; a closing tag inside the content is defused so that no content can end the block early.</summary>
    public static void Append(StringBuilder text, string open, string close, string content)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(content);
        var safe = content.Replace($"</{close}", $"<\\/{close}", StringComparison.OrdinalIgnoreCase);
        text.Append('\n').Append('<').Append(open).Append(">\n").Append(safe).Append("\n</").Append(close).Append(">\n");
    }

    /// <summary>
    /// The block <c>&lt;daten typ="quellen"&gt;</c> with the facts and text of each source, at most
    /// <paramref name="maxCharacters"/> of text per source (default <see cref="MaxSourceCharacters"/>).
    /// </summary>
    public static void AppendSources(StringBuilder text, IEnumerable<SourceId> ids, SourceRegistry sources, int maxCharacters = MaxSourceCharacters)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(sources);
        Append(text, "daten typ=\"quellen\"", "daten", string.Join("\n\n", ids.Distinct().Select(id =>
            sources.TryGet(id, out var source) ? Describe(source, maxCharacters) : $"## {id.Value}\n(Text nicht verfügbar)")));
    }

    /// <summary>
    /// The function of a speaker in plain words: Parlament-RAG gives a code with the gender as suffix («BR-M» is a
    /// male member of the Federal Council, not the party «M»). Members («Mit-…») get none; unknown codes stay as given.
    /// </summary>
    public static string? Function(string? code) => code switch
    {
        null or "" => null,
        _ when code.StartsWith("Mit-", StringComparison.Ordinal) => null,
        "BR-M" => "Bundesrat",
        "BR-F" => "Bundesrätin",
        "BPR-M" => "Bundespräsident",
        "BPR-F" => "Bundespräsidentin",
        "VPBR-M" => "Vizepräsident des Bundesrates",
        "VPBR-F" => "Vizepräsidentin des Bundesrates",
        "1VP-M" => "erster Vizepräsident des Rates",
        "1VP-F" => "erste Vizepräsidentin des Rates",
        _ => $"Funktion {code}",
    };

    /// <summary>Id, facts (type, speaker, council, date, business, title) and text, at most <paramref name="maxCharacters"/>.</summary>
    public static string Describe(RetrievedSource source, int maxCharacters = MaxSourceCharacters)
    {
        ArgumentNullException.ThrowIfNull(source);
        var facts = new List<string> { $"Typ: {source.SourceType}" };
        if (source.SpeakerName is not null)
        {
            facts.Add($"Redner/in: {source.SpeakerName}{(source.ParlGroup is null ? "" : $" ({source.ParlGroup})")}"
                + (Function(source.SpeakerFunction) is { } function ? $", {function}" : ""));
        }

        if (source.Council is not null)
        {
            facts.Add($"Rat: {source.Council}");
        }

        if (source.Date is { } date)
        {
            facts.Add($"Datum: {date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}");
        }

        if (source.BusinessNumbers.Count > 0)
        {
            facts.Add($"Geschäft: {string.Join(", ", source.BusinessNumbers)}");
        }

        if (source.Title is not null)
        {
            facts.Add($"Titel: {OneLine(source.Title)}");
        }

        var text = string.Join("\n…\n", source.Texts.Select(part => part.Trim()));
        if (text.Length > maxCharacters)
        {
            text = text[..maxCharacters].TrimEnd() + " […]";
        }

        return $"## {source.Id.Value}\n{string.Join(" · ", facts)}\nText:\n{text}";
    }

    public static string OneLine(string text) => Whitespace().Replace(text ?? "", " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
