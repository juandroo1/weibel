using System.Diagnostics;

using Weibel.Core.Telemetry;

namespace Weibel.Core.Tests.Telemetry;

/// <summary>The filter for API keys in spans and texts (spec 004, plan.md, section 4; AK-3.5).</summary>
public class SecretRedactionTests
{
    private const string Key = "sk-ant-api03-AbCdEf_0123-xyzXYZ987654";

    [Theory]
    [InlineData("Fehler mit " + Key + " beim Abruf", "Fehler mit sk-ant-*** beim Abruf")]
    [InlineData(Key + " und " + Key, "sk-ant-*** und sk-ant-***")]
    [InlineData("nur sk-ant-kurz", "nur sk-ant-kurz")]
    [InlineData("kein Schlüssel", "kein Schlüssel")]
    public void Keys_are_replaced_in_text(string text, string expected) => Assert.Equal(expected, SecretRedaction.Redact(text));

    [Fact]
    public void Null_stays_null() => Assert.Null(SecretRedaction.Redact(null));

    [Fact]
    public void The_processor_filters_tags_status_and_name_of_a_span()
    {
        using var activity = new Activity("abruf " + Key);
        activity.SetTag("fehler", "401 für " + Key);
        activity.SetTag("anzahl", 3);
        activity.SetTag("ok", "nichts Geheimes");
        activity.SetStatus(ActivityStatusCode.Error, "abgelehnt: " + Key);
        activity.Start();
        activity.Stop();

        new SecretRedactionProcessor().OnEnd(activity);

        Assert.Equal("401 für sk-ant-***", activity.GetTagItem("fehler"));
        Assert.Equal(3, activity.GetTagItem("anzahl"));
        Assert.Equal("nichts Geheimes", activity.GetTagItem("ok"));
        Assert.Equal("abgelehnt: sk-ant-***", activity.StatusDescription);
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.DoesNotContain(Key, activity.DisplayName, StringComparison.Ordinal);
    }
}
