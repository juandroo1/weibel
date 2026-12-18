using System.Net;

using Anthropic.Exceptions;

namespace Weibel.Core.Llm;

/// <summary>
/// Why Anthropic refused or failed a request (spec 004, AK-5.3), so that a surface can say what to do next. Stored in
/// <c>run.json</c> as <c>llm_failure</c>.
/// </summary>
public enum LlmFailure
{
    /// <summary>401: the key is wrong or revoked.</summary>
    InvalidKey,

    /// <summary>403: the key may not use the model or the API.</summary>
    NoPermission,

    /// <summary>400 with a note on the credit balance: the account has no credit left.</summary>
    NoCredit,

    /// <summary>429: too many requests or tokens for this key.</summary>
    RateLimited,

    /// <summary>529 and other 5xx: Anthropic is overloaded or has a problem.</summary>
    Overloaded,
}

/// <summary>Sorts the exceptions of the Anthropic SDK into <see cref="LlmFailure"/>.</summary>
public static class LlmFailures
{
    /// <summary>The kind of the first Anthropic error in the chain of inner exceptions; null for anything else.</summary>
    public static LlmFailure? Classify(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is AnthropicApiException api && Of(api) is { } kind)
            {
                return kind;
            }

            if (current is AggregateException aggregate)
            {
                return aggregate.InnerExceptions.Select(Classify).FirstOrDefault(found => found is not null);
            }
        }

        return null;
    }

    private static LlmFailure? Of(AnthropicApiException exception) => (int)exception.StatusCode switch
    {
        (int)HttpStatusCode.Unauthorized => LlmFailure.InvalidKey,
        (int)HttpStatusCode.Forbidden => LlmFailure.NoPermission,
        (int)HttpStatusCode.TooManyRequests => LlmFailure.RateLimited,
        (int)HttpStatusCode.BadRequest when IsCredit(exception) => LlmFailure.NoCredit,
        >= 500 and < 600 => LlmFailure.Overloaded,
        _ => null,
    };

    /// <summary>Anthropic answers an empty balance with 400 and «Your credit balance is too low …».</summary>
    private static bool IsCredit(AnthropicApiException exception) =>
        (exception.ResponseBody ?? exception.Message).Contains("credit balance", StringComparison.OrdinalIgnoreCase);
}
