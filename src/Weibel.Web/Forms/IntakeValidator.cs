using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

using Weibel.Core.Requests;
using Weibel.Web.Hosting;
using Weibel.Workflow.Intake;

namespace Weibel.Web.Forms;

/// <summary>
/// Validation of <see cref="NewRunForm"/> with the intake of the CLI (spec 002, AK-1.2): same rules, same messages,
/// each at its field. After leaving a field only the fields already edited show their messages; on submit all do.
/// </summary>
public sealed class IntakeValidator : ComponentBase, IDisposable
{
    private ValidationMessageStore? messages;
    private EditContext? subscribed;
    private bool submitted;

    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    [Inject]
    private TimeProvider Clock { get; set; } = default!;

    [Inject]
    private WebSettings Settings { get; set; } = default!;

    /// <summary>The checked request after the last validation, or null while an input is invalid.</summary>
    public BriefingRequest? Request { get; private set; }

    protected override void OnParametersSet()
    {
        if (EditContext is null)
        {
            throw new InvalidOperationException($"{nameof(IntakeValidator)} gehört in ein EditForm.");
        }

        if (EditContext == subscribed)
        {
            return;
        }

        Unsubscribe();
        subscribed = EditContext;
        messages = new ValidationMessageStore(EditContext);
        EditContext.OnFieldChanged += FieldChanged;
        EditContext.OnValidationRequested += ValidationRequested;
    }

    private void FieldChanged(object? sender, FieldChangedEventArgs e) => Validate();

    private void ValidationRequested(object? sender, ValidationRequestedEventArgs e)
    {
        submitted = true;
        Validate();
    }

    private void Validate()
    {
        var context = subscribed!;
        var form = (NewRunForm)context.Model;
        messages!.Clear();

        var (input, bufferError) = form.ToInput();
        List<IntakeError> errors = [];
        Request = null;
        if (input is null)
        {
            errors.Add(new IntakeError(IntakeField.Buffer, bufferError!));
        }
        else
        {
            var result = new Intake(Clock, Settings.Weibel.Workflow).Validate(input);
            Request = result.Request;
            errors.AddRange(result.FieldErrors);
        }

        foreach (var error in errors)
        {
            var field = context.Field(NewRunForm.PropertyOf(error.Field));
            if (submitted || context.IsModified(field))
            {
                messages.Add(field, error.Message);
            }
        }

        context.NotifyValidationStateChanged();
    }

    private void Unsubscribe()
    {
        if (subscribed is not null)
        {
            subscribed.OnFieldChanged -= FieldChanged;
            subscribed.OnValidationRequested -= ValidationRequested;
            messages?.Clear();
            subscribed = null;
        }
    }

    public void Dispose() => Unsubscribe();
}
