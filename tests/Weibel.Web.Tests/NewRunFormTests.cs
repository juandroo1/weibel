using Weibel.Web.Forms;

namespace Weibel.Web.Tests;

/// <summary>The form model (spec 002, AK-1.2, AK-7.3): what phones send is accepted like on the desktop.</summary>
public sealed class NewRunFormTests
{
    [Theory]
    [InlineData("10:00", "10:00")]
    [InlineData("10:00:00", "10:00")]
    [InlineData("09:30:00.000", "09:30")]
    [InlineData("10:00:30", "10:00:30")]
    [InlineData("10 Uhr", "10 Uhr")]
    [InlineData(null, null)]
    public void Zero_seconds_of_a_phone_are_dropped_anything_else_stays_for_the_intake(string? sent, string? expected)
    {
        var form = new NewRunForm { Date = "2026-12-08", Time = sent, From = "Muri bei Bern", Topic = "Ausbau Bahninfrastruktur" };

        Assert.Equal(expected, form.ToInput().Input!.Time);
    }
}
