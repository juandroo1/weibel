using System.Diagnostics;

using OpenTelemetry.Trace;

using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

public class WebSamplerTests
{
    [Theory]
    [InlineData("GET /", SamplingDecision.RecordAndSample)]
    [InlineData("Route /runs -> Weibel.Web.Components.Pages.Runs", SamplingDecision.RecordAndSample)]
    [InlineData("Circuit abc", SamplingDecision.RecordAndSample)]
    [InlineData("weibel.brief", SamplingDecision.RecordAndSample)]
    [InlineData("Microsoft.AspNetCore.Components.Server.ComponentHub/DispatchBrowserEvent", SamplingDecision.RecordAndSample)]
    [InlineData("Microsoft.AspNetCore.Components.Server.ComponentHub/OnRenderCompleted", SamplingDecision.Drop)]
    [InlineData("Microsoft.AspNetCore.Components.Server.ComponentHub/EndInvokeJSFromDotNet", SamplingDecision.Drop)]
    public void Hub_messages_are_dropped_but_user_actions_stay(string name, SamplingDecision decision)
    {
        var parameters = new SamplingParameters(default, ActivityTraceId.CreateRandom(), name, ActivityKind.Server);

        Assert.Equal(decision, new WebSampler().ShouldSample(parameters).Decision);
    }
}
