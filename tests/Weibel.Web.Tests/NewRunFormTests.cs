using Weibel.Web.Forms;
using Weibel.Workflow.Intake;

namespace Weibel.Web.Tests;

/// <summary>
/// The form model (spec 002, AK-1.2, AK-7.3; spec 003, AK-3.4): what phones send is accepted like on the desktop, and
/// the shared field goes to the intake as topic or as business number.
/// </summary>
public sealed class NewRunFormTests
{
    private static NewRunForm Form(string? subject = "Ausbau Bahninfrastruktur", string? time = "10:00", string? buffer = "30") =>
        new() { Date = "2026-12-08", Time = time, From = "Muri bei Bern", Subject = subject, Buffer = buffer };

    [Theory]
    [InlineData("10:00", "10:00")]
    [InlineData("10:00:00", "10:00")]
    [InlineData("09:30:00.000", "09:30")]
    [InlineData("10:00:30", "10:00:30")]
    [InlineData("10 Uhr", "10 Uhr")]
    [InlineData(null, null)]
    public void Zero_seconds_of_a_phone_are_dropped_anything_else_stays_for_the_intake(string? sent, string? expected)
    {
        Assert.Equal(expected, Form(time: sent).ToInput().Input.Time);
    }

    [Theory]
    [InlineData("24.012", SubjectKind.BusinessNumber, "24.012")]
    [InlineData("23.4010", SubjectKind.BusinessNumber, "23.4010")]
    [InlineData("  24.012 ", SubjectKind.BusinessNumber, "24.012")]
    [InlineData("Ausbau Bahninfrastruktur", SubjectKind.Topic, "Ausbau Bahninfrastruktur")]
    [InlineData(" Bahn 24.012 ", SubjectKind.Topic, "Bahn 24.012")]
    [InlineData("13. AHV-Rente", SubjectKind.Topic, "13. AHV-Rente")]
    [InlineData("1234", SubjectKind.Malformed, "1234")]
    [InlineData("24.12", SubjectKind.Malformed, "24.12")]
    [InlineData("24.01234", SubjectKind.Malformed, "24.01234")]
    [InlineData("2024.012", SubjectKind.Malformed, "2024.012")]
    [InlineData("", SubjectKind.Empty, null)]
    [InlineData("   ", SubjectKind.Empty, null)]
    [InlineData(null, SubjectKind.Empty, null)]
    public void The_shared_field_is_a_business_number_only_in_the_format_of_the_intake(string? subject, SubjectKind kind, string? value)
    {
        Assert.Equal((kind, value), NewRunForm.Detect(subject));
    }

    [Fact]
    public void A_business_number_goes_to_the_intake_as_business_number()
    {
        var (input, errors) = Form(" 24.012 ").ToInput();

        Assert.Empty(errors);
        Assert.Equal("24.012", input.BusinessNumber);
        Assert.Null(input.Topic);
    }

    [Fact]
    public void Anything_else_goes_to_the_intake_as_topic()
    {
        var (input, errors) = Form("Bahn 24.012").ToInput();

        Assert.Empty(errors);
        Assert.Equal("Bahn 24.012", input.Topic);
        Assert.Null(input.BusinessNumber);
    }

    [Fact]
    public void Digits_in_another_format_are_no_topic_and_an_error_of_the_shared_field()
    {
        var (input, errors) = Form("24.12").ToInput();

        var error = Assert.Single(errors);
        Assert.Equal(NewRunForm.MalformedBusinessNumber, error.Message);
        Assert.Equal(nameof(NewRunForm.Subject), NewRunForm.PropertyOf(error.Field));
        Assert.Null(input.Topic);
        Assert.Null(input.BusinessNumber);
    }

    [Fact]
    public void Messages_of_the_intake_on_topic_or_business_number_belong_to_the_shared_field()
    {
        Assert.Equal(nameof(NewRunForm.Subject), NewRunForm.PropertyOf(IntakeField.Topic));
        Assert.Equal(nameof(NewRunForm.Subject), NewRunForm.PropertyOf(IntakeField.BusinessNumber));
    }

    [Fact]
    public void A_buffer_that_is_no_whole_number_is_an_error_and_the_rest_still_goes_to_the_intake()
    {
        var (input, errors) = Form(buffer: "12.5").ToInput();

        Assert.Equal(IntakeField.Buffer, Assert.Single(errors).Field);
        Assert.Null(input.BufferMinutes);
        Assert.Equal("Ausbau Bahninfrastruktur", input.Topic);
    }
}
