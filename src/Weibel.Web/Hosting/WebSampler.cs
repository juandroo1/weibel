using OpenTelemetry.Trace;

namespace Weibel.Web.Hosting;

/// <summary>
/// Drops the spans of Blazor's hub messages (render acknowledgements, JS interop answers, …): one trace per render
/// would bury the runs in the Aspire Dashboard. User actions (<c>DispatchBrowserEvent</c>), page requests,
/// navigation and the circuit stay.
/// </summary>
public sealed class WebSampler : Sampler
{
    private const string HubPrefix = "Microsoft.AspNetCore.Components.Server.ComponentHub/";

    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters) =>
        samplingParameters.Name.StartsWith(HubPrefix, StringComparison.Ordinal)
        && !samplingParameters.Name.EndsWith("/DispatchBrowserEvent", StringComparison.Ordinal)
            ? new SamplingResult(SamplingDecision.Drop)
            : new SamplingResult(SamplingDecision.RecordAndSample);
}
