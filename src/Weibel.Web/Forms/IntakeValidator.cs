using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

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

        // The errors of the form come first; the intake then sees those fields empty and would only repeat them.
        var (input, formErrors) = form.ToInput();
        var withFormError = formErrors.Select(error => NewRunForm.PropertyOf(error.Field)).ToHashSet(StringComparer.Ordinal);
        List<IntakeError> errors = [.. formErrors];
        errors.AddRange(new Intake(Clock, Settings.Weibel.Workflow).Validate(input).FieldErrors
            .Where(error => !withFormError.Contains(NewRunForm.PropertyOf(error.Field))));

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
