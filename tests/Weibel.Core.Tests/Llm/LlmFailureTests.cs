using System.Net;
using System.Text;

using Anthropic;

using Microsoft.Extensions.AI;

using Weibel.Core.Llm;

namespace Weibel.Core.Tests.Llm;

/// <summary>Errors of Anthropic in categories (spec 004, AK-5.3), with real exceptions of the SDK against a fake answer, without network.</summary>
public sealed class LlmFailureTests
{
    private const string Key = "sk-ant-api03-FailureTestKey0123456789abcdefWXYZ";

    private sealed class Answer(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(respond());
    }

    private static HttpResponseMessage Error(int status, string type, string message) => new((HttpStatusCode)status)
    {
        Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new { type = "error", error = new { type, message } }), Encoding.UTF8, "application/json"),
    };

    /// <summary>The exception the SDK throws for one answer of Anthropic.</summary>
    internal static async Task<Exception> ThrownAsync(Func<HttpResponseMessage> respond)
    {
        var client = new AnthropicClient { ApiKey = Key, HttpClient = new HttpClient(new Answer(respond)), MaxRetries = 0 }.AsIChatClient("claude-sonnet-5-5", 100);
        return await Assert.ThrowsAnyAsync<Exception>(() => client.GetResponseAsync("Hallo", cancellationToken: TestContext.Current.CancellationToken));
    }

    public static TheoryData<int, string, string, LlmFailure?> Answers => new()
    {
        { 401, "authentication_error", "invalid x-api-key", LlmFailure.InvalidKey },
        { 403, "permission_error", "Your API key does not have permission to use the specified resource.", LlmFailure.NoPermission },
        { 400, "invalid_request_error", "Your credit balance is too low to access the Anthropic API. Please go to Plans & Billing to upgrade or purchase credits.", LlmFailure.NoCredit },
        { 400, "invalid_request_error", "max_tokens: Field required", null },
        { 429, "rate_limit_error", "Number of request tokens has exceeded your per-minute rate limit", LlmFailure.RateLimited },
        { 529, "overloaded_error", "Overloaded", LlmFailure.Overloaded },
        { 500, "api_error", "Internal server error", LlmFailure.Overloaded },
        { 404, "not_found_error", "model: claude-x", null },
    };

    [Theory]
    [MemberData(nameof(Answers))]
    public async Task Each_answer_of_anthropic_gets_its_category(int status, string type, string message, LlmFailure? expected)
    {
        var exception = await ThrownAsync(() => Error(status, type, message));

        Assert.Equal(expected, LlmFailures.Classify(exception));
    }

    [Fact]
    public async Task The_category_is_found_inside_other_exceptions()
    {
        var exception = await ThrownAsync(() => Error(401, "authentication_error", "invalid x-api-key"));

        Assert.Equal(LlmFailure.InvalidKey, LlmFailures.Classify(new InvalidOperationException("Agent", exception)));
        Assert.Equal(LlmFailure.InvalidKey, LlmFailures.Classify(new AggregateException(new TimeoutException(), exception)));
    }

    [Fact]
    public async Task A_network_error_and_other_exceptions_have_no_category()
    {
        var exception = await ThrownAsync(() => throw new HttpRequestException("Keine Verbindung."));

        Assert.Null(LlmFailures.Classify(exception));
        Assert.Null(LlmFailures.Classify(new InvalidOperationException("Kein Anthropic.")));
        Assert.Null(LlmFailures.Classify(null));
    }
}
