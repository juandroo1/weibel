namespace Weibel.Web.Components.Ui;

/// <summary>Weight of an action (AK-2.2 of spec 003): one primary action per page, the others secondary.</summary>
public enum ButtonVariant
{
    Primary,
    Secondary,
    Danger,
    Link,
}

/// <summary>Kind of a notice; colour and symbol only in addition to the text.</summary>
public enum NoticeKind
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>State of a step in the course of a briefing.</summary>
public enum StepperState
{
    Pending,
    Active,
    Done,
    Failed,
    Skipped,

    /// <summary>Stopped because the person cancelled the briefing: no error, grey.</summary>
    Stopped,
}

/// <summary>State of something a briefing needs before it starts (parliament data, timetable, language model).</summary>
public enum ReadinessState
{
    Checking,
    Ready,
    NotReady,
}

/// <summary>Symbols of <see cref="Icon"/>.</summary>
public enum IconName
{
    Check,
    Cross,
    Alert,
    Info,
    ChevronDown,
    ArrowLeft,
    Download,
    External,
    Clock,
}

/// <summary>A step of <see cref="Stepper"/>.</summary>
/// <param name="Name">Name of the step in everyday language (glossary, plan.md of spec 003, section 4).</param>
/// <param name="Detail">Optional line under the name, e.g. how long the step took.</param>
/// <param name="StateLabel">Words for the state instead of the usual ones, e.g. «wartet auf dich» or «abgebrochen».</param>
/// <param name="Id">Written to <c>data-step</c>, for tests and styles.</param>
public sealed record StepperStep(string Name, StepperState State, string? Detail = null, string? StateLabel = null, string? Id = null);

/// <summary>A stage of <see cref="Stepper"/>; with more than one step, the steps run at the same time.</summary>
public sealed record StepperStage(IReadOnlyList<StepperStep> Steps)
{
    public StepperStage(params StepperStep[] steps)
        : this((IReadOnlyList<StepperStep>)steps)
    {
    }
}

/// <summary>An entry of <see cref="ReadinessLine"/>.</summary>
/// <param name="Hint">What is wrong and what to do, shown when the entry is not ready.</param>
/// <param name="Blocking">Not ready stops the start (red); otherwise a briefing is still possible (orange).</param>
/// <param name="Note">Shown when ready, e.g. the model with accounts (spec 004, AK-5.2).</param>
/// <param name="LinkHref">A link after the hint when not ready, e.g. to the account.</param>
public sealed record ReadinessItem(string Name, ReadinessState State, string? Hint = null, bool Blocking = true, string? Note = null, string? LinkHref = null, string? LinkText = null);
