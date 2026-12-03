using System.Diagnostics;

using Microsoft.Extensions.AI;

using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Core.Telemetry;
using Weibel.Tests.Shared;

namespace Weibel.Core.Tests.Telemetry;

/// <summary>AK-9.1: a span per LLM call with duration and tokens; prompts only with WEIBEL_TRACE_SENSITIVE.</summary>
[Collection(nameof(ActivityTests))]
public class LlmTelemetryTests
{
    private const string Prompt = "Geheime Frage zur Vorlage 24.012";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<Activity> CallAsync(params (string, string?)[] variables)
    {
        using var recorder = new ActivityRecorder(WeibelTelemetry.LlmSourceName);
        var config = WeibelConfiguration.Load(TestConfiguration.From(variables));
        using var client = ChatClientFactory.Create(config, "claude-sonnet-5-5", backend: new FakeChatClient(FakeChatClient.Text("Antwort", 1234, 56)));

        await client.GetResponseAsync(Prompt, cancellationToken: Token);

        return Assert.Single(recorder.Completed);
    }

    private static bool CarriesPrompt(Activity activity) =>
        activity.TagObjects.Any(tag => tag.Value?.ToString()?.Contains(Prompt, StringComparison.Ordinal) == true)
        || activity.Events.Any(e => e.Tags.Any(tag => tag.Value?.ToString()?.Contains(Prompt, StringComparison.Ordinal) == true));

    [Fact]
    public async Task Every_llm_call_is_a_span_with_tokens()
    {
        var activity = await CallAsync();

        Assert.StartsWith("chat", activity.DisplayName, StringComparison.Ordinal);
        Assert.Equal(1234, Convert.ToInt64(activity.GetTagItem("gen_ai.usage.input_tokens"), System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(56, Convert.ToInt64(activity.GetTagItem("gen_ai.usage.output_tokens"), System.Globalization.CultureInfo.InvariantCulture));
        Assert.True(activity.Duration > TimeSpan.Zero);
    }

    [Fact]
    public async Task Prompts_stay_out_of_the_trace_by_default()
    {
        Assert.False(CarriesPrompt(await CallAsync()));
    }

    [Fact]
    public async Task Prompts_are_traced_only_when_enabled()
    {
        Assert.True(CarriesPrompt(await CallAsync(("WEIBEL_TRACE_SENSITIVE", "true"))));
    }

    [Fact]
    public void The_tracer_listens_to_weibel_and_the_agent_framework()
    {
        using var tracer = WeibelTelemetry.Start(new TelemetryOptions { OtlpEndpoint = "http://127.0.0.1:4317" });

        Assert.True(new ActivitySource(WeibelTelemetry.LlmSourceName).HasListeners());
        Assert.True(new ActivitySource("Weibel.Mcp").HasListeners());
        Assert.True(new ActivitySource(WeibelTelemetry.SourceName).HasListeners());
        Assert.True(new ActivitySource("Microsoft.Agents.AI.Workflows.InProcess").HasListeners());
    }
}
