using System.ComponentModel;
using System.Text.Json.Serialization;

using Weibel.Core.Budget;

namespace Weibel.Evals.Judging;

/// <summary>What the judge answers (structured output, plan.md, section 8).</summary>
[Description("Bewertung des Briefings nach der Rubrik")]
public sealed record JudgeAnswer(
    [property: JsonPropertyName("sentences"), Description("Ein Eintrag pro Satz des Briefings")] IReadOnlyList<JudgeSentenceAnswer> Sentences,
    [property: JsonPropertyName("on_topic"), Description("true, wenn das Briefing als Ganzes das Thema der Rubrik behandelt")] bool OnTopic,
    [property: JsonPropertyName("topic_reason"), Description("Ein Satz zur Begründung")] string? TopicReason);

[Description("Urteil zu einem Satz")]
public sealed record JudgeSentenceAnswer(
    [property: JsonPropertyName("sentence"), Description("ID des Satzes, z. B. S3")] string Sentence,
    [property: JsonPropertyName("supported"), Description("true, wenn die Quellen des Satzes die Aussage belegen")] bool Supported,
    [property: JsonPropertyName("neutral"), Description("false, wenn der Satz wertet oder eine Seite bevorzugt")] bool Neutral,
    [property: JsonPropertyName("reason"), Description("Kurz, auf Deutsch; leer, wenn beides erfüllt ist")] string? Reason);

/// <summary>The judge's verdict on one sentence of the briefing, with the sentence for the hand check.</summary>
public sealed record JudgeSentence(string Sentence, string Text, IReadOnlyList<string> Sources, bool Supported, bool Neutral, string? Reason);

/// <summary>
/// Checked verdict of the judge: faithfulness (share of supported sentences), sentences that are not neutral, on
/// topic; with the usage of the judge's own budget.
/// </summary>
public sealed record JudgeResult(
    string Model, double Faithfulness, int NonNeutral, bool OnTopic, string? TopicReason, IReadOnlyList<JudgeSentence> Sentences, BudgetUsage Usage);
