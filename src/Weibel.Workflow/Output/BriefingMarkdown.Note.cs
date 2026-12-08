using System.Globalization;
using System.Text;

using Weibel.Agents.Author;
using Weibel.Agents.Review;
using Weibel.Agents.Travel;
using Weibel.Core.Requests;
using Weibel.Workflow.Checks;

namespace Weibel.Workflow.Output;

/// <summary>The «Prüfvermerk» (AK-5.4, AK-6.1) in the language of the request.</summary>
public static partial class BriefingMarkdown
{
    /// <summary>The heading of the «Prüfvermerk» in every language, for the web UI to find the section.</summary>
    public static IReadOnlyList<string> NoteHeadings { get; } = [NoteTexts.German.Heading, NoteTexts.French.Heading];

    public static string Note(FactCheckNote note, BriefingLanguage language)
    {
        ArgumentNullException.ThrowIfNull(note);
        var t = language == BriefingLanguage.Fr ? NoteTexts.French : NoteTexts.German;
        var text = new StringBuilder();
        if (note.Skipped)
        {
            text.Append(t.Skipped).Append('\n');
        }
        else if (note.Passed)
        {
            text.Append(t.Passed).Append(' ').Append(note.ReviewerUsed ? t.ReviewerFoundNothing : t.WithoutReviewer).Append('\n');
        }

        if (!note.Skipped)
        {
            text.Append(string.Format(CultureInfo.InvariantCulture, t.Rounds, note.RevisionRounds)).Append('\n');
        }

        if (note.ReviewerUsed && !note.ReviewerCheckedFinal)
        {
            text.Append(t.ReviewerSkipped).Append('\n');
        }

        if (note.RemovedSentences.Count > 0)
        {
            text.Append('\n').Append(t.Removed).Append('\n');
            foreach (var sentence in note.RemovedSentences)
            {
                text.Append(CultureInfo.InvariantCulture, $"- {(sentence.Sentence.Length == 0 ? t.Withheld : $"«{sentence.Sentence}»")} ({string.Join(", ", sentence.Reasons.Select(t.Reason))})\n");
            }
        }

        if (note.DroppedSourceIds.Count > 0)
        {
            text.Append('\n').Append(t.DroppedSources).Append(' ').Append(string.Join(", ", note.DroppedSourceIds)).Append(".\n");
        }

        if (note.OpenReviewIssues.Count > 0)
        {
            text.Append('\n').Append(t.Open).Append('\n');
            foreach (var issue in note.OpenReviewIssues)
            {
                text.Append(CultureInfo.InvariantCulture, $"- «{issue.Sentence}»: {issue.Problem} ({(issue.Severity == ReviewSeverity.Major ? t.Major : t.Minor)})\n");
            }
        }

        if (note.TooLongWords is { } words)
        {
            text.Append('\n').Append(string.Format(CultureInfo.InvariantCulture, t.TooLong, words, AuthorAgent.MaxWords)).Append('\n');
        }

        if (note.TravelIssues.Count > 0)
        {
            text.Append('\n').Append(t.Travel).Append('\n');
            foreach (var issue in note.TravelIssues)
            {
                text.Append("- ").Append(t.TravelIssue(issue)).Append('\n');
            }
        }

        return text.ToString().TrimEnd();
    }

    private sealed record NoteTexts(
        string Heading,
        string Passed,
        string ReviewerFoundNothing,
        string WithoutReviewer,
        string Rounds,
        string ReviewerSkipped,
        string Removed,
        string[] Reasons,
        string DroppedSources,
        string Open,
        string Major,
        string Minor,
        string TooLong,
        string Travel,
        string[] Roles,
        string[] TravelKinds,
        bool UseMessages,
        string Skipped,
        string Withheld)
    {
        public static readonly NoteTexts German = new(
            "Prüfvermerk",
            "Faktencheck bestanden: Jeder Satz ist belegt, alle Quellen wurden in diesem Lauf abgerufen, wörtliche Zitate stehen im Quelltext.",
            "Der Prüfer fand keine Mängel.",
            "Ohne Prüf-Agent.",
            "Revisionsrunden: {0}.",
            "Der Prüfer hat die letzte Fassung nicht geprüft, weil deterministische Mängel bestanden.",
            "Entfernte Sätze:",
            ["ohne gültige Quelle", "unbekannte Quelle", "mehrere Sätze in einem Eintrag", "Zitat nicht im Quelltext", "zu lang", "vertrauliche Angaben aus den Instruktionen"],
            "Entfernte unbekannte Quellen:",
            "Offene Mängel des Prüfers:",
            "schwer",
            "leicht",
            "Länge: {0} Wörter, mehr als die erlaubten {1}.",
            "Anreise:",
            ["Empfehlung", "Alternative"],
            [],
            UseMessages: true,
            "Faktencheck entfallen: Ohne Recherche gibt es keine Aussagen zu prüfen.",
            "Ein Satz (Text zurückgehalten)");

        public static readonly NoteTexts French = new(
            "Note de vérification",
            "Vérification réussie: chaque phrase est étayée, toutes les sources ont été consultées pendant cette exécution, les citations figurent dans le texte source.",
            "Le vérificateur n'a trouvé aucun défaut.",
            "Sans agent vérificateur.",
            "Tours de révision: {0}.",
            "Le vérificateur n'a pas examiné la dernière version, car des défauts déterministes subsistaient.",
            "Phrases supprimées:",
            ["sans source valide", "source inconnue", "plusieurs phrases dans une entrée", "citation absente du texte source", "trop long", "informations confidentielles des instructions"],
            "Sources inconnues supprimées:",
            "Défauts ouverts du vérificateur:",
            "grave",
            "mineur",
            "Longueur: {0} mots, plus que les {1} autorisés.",
            "Trajet:",
            ["Recommandation", "Alternative"],
            [
                "heure illisible ou départ après l'arrivée",
                "arrive après l'heure limite",
                "absente des résultats de Perron de cette exécution, supprimée",
                "une correspondance plus tardive arrivant à temps a été ignorée",
                "ne part pas avant la recommandation",
                "mène à une autre destination, supprimée",
                "contient des informations confidentielles des instructions, supprimée",
            ],
            UseMessages: false,
            "Vérification des faits supprimée: sans recherche, il n'y a pas d'affirmations à vérifier.",
            "Une phrase (texte retenu)");

        public string Reason(BriefingIssueKind kind) => Reasons[(int)kind];

        public string TravelIssue(TravelIssue issue) => UseMessages
            ? issue.RemovesConnection ? $"{issue.Message} Entfernt." : issue.Message
            : $"{Roles[(int)issue.Role]}: {TravelKinds[(int)issue.Kind]}.";
    }
}
