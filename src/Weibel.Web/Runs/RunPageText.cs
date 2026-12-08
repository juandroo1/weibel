using Weibel.Workflow.Runs;

namespace Weibel.Web.Runs;

/// <summary>
/// Words of the page of a briefing (spec 003, task 1.2, AK-4.1, AK-5.1, AK-5.2): step names after the glossary and
/// messages in plain language. The technical message stays under «Technische Angaben».
/// </summary>
public static class RunPageText
{
    public const string Waiting =
        "Das dauert meist wenige Minuten. Du kannst die Seite verlassen: Das Briefing entsteht weiter, du findest es unter «Briefings».";

    public const string InTerminal =
        "Dieses Briefing entsteht gerade im Terminal. Den Ablauf siehst du dort; diese Seite liest den Stand alle 5 Sekunden neu.";

    public const string FailedTitle = "Das Briefing konnte nicht erstellt werden.";

    public const string FailedText =
        "Etwas ist unterwegs schiefgegangen. Versuche es mit einem neuen Briefing noch einmal; bleibt der Fehler, helfen die technischen Angaben weiter.";

    public const string BudgetTitle = "Das Briefing wurde gestoppt: Das Kostenlimit ist erreicht.";

    public const string BudgetText =
        "So bleiben die Kosten begrenzt. Versuche es mit einem engeren Thema oder einer Geschäftsnummer noch einmal.";

    public const string CancelledTitle = "Du hast das Briefing abgebrochen.";

    public const string ShutdownTitle = "Das Briefing wurde abgebrochen, weil Weibel beendet wurde.";

    public const string CancelledText = "Es entsteht kein Briefing, und es lässt sich nicht fortsetzen.";

    public const string InterruptedTitle = "Das Briefing wurde unterbrochen.";

    public const string InterruptedText =
        "Weibel wurde beendet, während es entstand, zum Beispiel durch einen Absturz oder ein geschlossenes Terminal. Fortsetzen lässt es sich nicht.";

    public const string RejectedText = "Starte ein neues Briefing, wenn du es noch brauchst.";

    /// <summary>«Kein Briefing: Du hast es dreimal abgelehnt.»</summary>
    public static string RejectedTitle(int rejections) => $"Kein Briefing: Du hast es {Times(rejections)} abgelehnt.";

    /// <summary>The name of a step after the glossary; the author revises once there is a round or a rejection.</summary>
    public static string StepName(RunStep step, int round = 0, int version = 0) => step switch
    {
        RunStep.Research => "Parlament durchsuchen",
        RunStep.Travel => "Anreise planen",
        RunStep.Single => "Recherche und Anreise",
        RunStep.Author => round > 0 || version > 0 ? "Briefing überarbeiten" : "Briefing schreiben",
        RunStep.FactCheck => "Belege prüfen",
        RunStep.Reviewer => "Inhalt prüfen",
        RunStep.Cleanup => "Unbelegtes entfernen",
        RunStep.Approval => "Deine Freigabe",
        RunStep.Output => "Dateien erstellen",
        _ => step.ToString(),
    };

    /// <summary>Version and round as people count them: draft, revision n, round n + 1, after your comment n.</summary>
    public static string? Detail(RunStep step, int round, int version)
    {
        var detail = step switch
        {
            RunStep.Author => round == 0 ? "Entwurf" : $"Überarbeitung {round}",
            RunStep.FactCheck or RunStep.Reviewer => $"Runde {round + 1}",
            _ => null,
        };
        return version > 0 && step is RunStep.Author or RunStep.FactCheck or RunStep.Reviewer or RunStep.Cleanup
            ? $"{detail}{(detail is null ? "" : ", ")}nach deinem Kommentar {version}"
            : detail;
    }

    /// <summary>Title of the message at the end of a briefing that did not get to the approval.</summary>
    public static string EndTitle(RunStatus status, string? message) => status switch
    {
        RunStatus.BudgetExceeded => BudgetTitle,
        RunStatus.Cancelled when message == RunCoordinator.ShutdownMessage => ShutdownTitle,
        RunStatus.Cancelled => CancelledTitle,
        _ => FailedTitle,
    };

    public static string EndText(RunStatus status) => status switch
    {
        RunStatus.BudgetExceeded => BudgetText,
        RunStatus.Cancelled => CancelledText,
        _ => FailedText,
    };

    private static string Times(int count) => count switch
    {
        1 => "einmal",
        2 => "zweimal",
        3 => "dreimal",
        _ => $"{count}-mal",
    };
}
