using System.ComponentModel;
using System.Text.Json.Serialization;

using Weibel.Agents.Author;
using Weibel.Agents.Research;
using Weibel.Agents.Travel;

namespace Weibel.Agents.Single;

/// <summary>What the single agent answers (structured output): the fields of author and travel agent in one answer.</summary>
[Description("Briefing und Anreise")]
public sealed record SingleAnswer(
    [property: JsonPropertyName("about"), Description("Worum geht es")] IReadOnlyList<ParagraphAnswer> About,
    [property: JsonPropertyName("status"), Description("Stand des Geschäfts")] IReadOnlyList<ParagraphAnswer> Status,
    [property: JsonPropertyName("positions"), Description("Positionen im Rat")] IReadOnlyList<ParagraphAnswer> Positions,
    [property: JsonPropertyName("open_points"), Description("Offene Punkte")] IReadOnlyList<ParagraphAnswer> OpenPoints,
    [property: JsonPropertyName("gaps"), Description("Was sich nicht belegen liess; ausdrücklich, wenn die Quellen nicht ausreichen")] IReadOnlyList<string> Gaps,
    [property: JsonPropertyName("recommended"), Description("Späteste Verbindung, die rechtzeitig ankommt; null, wenn keine gefunden")] ConnectionAnswer? Recommended,
    [property: JsonPropertyName("alternative"), Description("Nächstfrühere Verbindung aus demselben Ergebnis; null, wenn keine")] ConnectionAnswer? Alternative,
    [property: JsonPropertyName("notes"), Description("Wahl der Haltestellen, Hinweise aus dem Ergebnis, oder dass keine Verbindung gefunden wurde")] IReadOnlyList<string> Notes);

/// <summary>
/// Checked first answer of the single agent, in the shapes the workflow uses: <see cref="Research"/> carries gaps,
/// «Datenstand» and refused calls (no findings: there is no research step), <see cref="Draft"/> the first version.
/// </summary>
public sealed record SingleResult(ResearchFindings Research, Briefing Draft, TravelPlan Travel);
