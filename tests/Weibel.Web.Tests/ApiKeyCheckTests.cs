using System.Net;

using Weibel.Web.Accounts;

namespace Weibel.Web.Tests;

/// <summary>The check of a key over the list of models (spec 004, AK-3.1, AK-3.2), against a fake Anthropic, without network and cost.</summary>
public class ApiKeyCheckTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static Task<ApiKeyCheckResult> CheckAsync(HttpMessageHandler handler, string key = FakeAnthropic.ValidKey, TimeSpan? timeout = null) =>
        new ApiKeyCheck(new Clients(handler), timeout).CheckAsync(key, Token);

    [Fact]
    public async Task A_key_with_all_three_models_is_valid_and_asks_only_for_the_list_of_models()
    {
        var anthropic = FakeAnthropic.Accepting();

        var result = await CheckAsync(anthropic);

        Assert.Equal(ApiKeyCheckOutcome.Valid, result.Outcome);
        var request = Assert.Single(anthropic.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/models", request.Path);
        Assert.Equal(FakeAnthropic.ValidKey, request.Key);
    }

    [Fact]
    public async Task Models_with_a_date_at_the_end_count()
    {
        var result = await CheckAsync(new FakeAnthropic(_ => FakeAnthropic.Models("claude-haiku-5-5-20261001", "claude-sonnet-5-5-20261001", "claude-opus-5-5", "claude-fable-5-2")));

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task A_missing_model_is_named()
    {
        var result = await CheckAsync(new FakeAnthropic(_ => FakeAnthropic.Models(WeibelModels.Haiku, WeibelModels.Sonnet)));

        Assert.Equal(ApiKeyCheckOutcome.ModelMissing, result.Outcome);
        Assert.Equal(WeibelModels.Opus, result.MissingModel);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "authentication_error", ApiKeyCheckOutcome.Invalid)]
    [InlineData(HttpStatusCode.Forbidden, "permission_error", ApiKeyCheckOutcome.NoPermission)]
    [InlineData(HttpStatusCode.TooManyRequests, "rate_limit_error", ApiKeyCheckOutcome.Unreachable)]
    [InlineData(HttpStatusCode.InternalServerError, "api_error", ApiKeyCheckOutcome.Unreachable)]
    [InlineData((HttpStatusCode)529, "overloaded_error", ApiKeyCheckOutcome.Unreachable)]
    public async Task Answers_of_anthropic_give_the_outcome(HttpStatusCode status, string type, ApiKeyCheckOutcome expected)
    {
        var result = await CheckAsync(new FakeAnthropic(_ => FakeAnthropic.Error(status, type)));

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task Without_network_anthropic_is_unreachable()
    {
        var result = await CheckAsync(new FakeAnthropic((Func<HttpRequestMessage, HttpResponseMessage>)(_ => throw new HttpRequestException("kein Netz"))));

        Assert.Equal(ApiKeyCheckOutcome.Unreachable, result.Outcome);
    }

    [Fact]
    public async Task After_the_time_limit_anthropic_is_unreachable()
    {
        var result = await CheckAsync(
            new FakeAnthropic(async request =>
            {
                await Task.Delay(TimeSpan.FromSeconds(30), Token);
                return FakeAnthropic.Models();
            }),
            timeout: TimeSpan.FromMilliseconds(200));

        Assert.Equal(ApiKeyCheckOutcome.Unreachable, result.Outcome);
    }
}
