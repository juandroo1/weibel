using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Models;

namespace Weibel.Web.Accounts;

public enum ApiKeyCheckOutcome
{
    Valid,

    /// <summary>401: Anthropic does not know the key.</summary>
    Invalid,

    /// <summary>403: the key may not list the models.</summary>
    NoPermission,

    /// <summary>One of the three models is not in the list.</summary>
    ModelMissing,

    /// <summary>No answer, a rate limit or an error of Anthropic: try again later.</summary>
    Unreachable,
}

public sealed record ApiKeyCheckResult(ApiKeyCheckOutcome Outcome, string? MissingModel = null)
{
    public bool IsValid => Outcome == ApiKeyCheckOutcome.Valid;
}

/// <summary>Checks a key without cost before it is stored (AK-3.1, AK-3.2).</summary>
public interface IApiKeyCheck
{
    Task<ApiKeyCheckResult> CheckAsync(string key, CancellationToken cancellationToken);
}

/// <summary>
/// The list of models of Anthropic (<c>GET /v1/models</c>, no tokens) with the key; it must contain the three
/// models of <see cref="WeibelModels"/>. Over the SDK that comes with <c>Microsoft.Agents.AI.Anthropic</c>, with a
/// <see cref="HttpClient"/> of the factory (tests replace its handler), 10 seconds, without retries.
/// </summary>
public sealed class ApiKeyCheck(IHttpClientFactory clients, TimeSpan? timeout = null) : IApiKeyCheck
{
    public const string ClientName = "anthropic";

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TimeSpan limitAfter = timeout ?? Timeout;

    public async Task<ApiKeyCheckResult> CheckAsync(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        using var http = clients.CreateClient(ClientName);
        var client = new AnthropicClient { ApiKey = key, HttpClient = http, MaxRetries = 0, Timeout = limitAfter };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(limitAfter);
        try
        {
            var page = await client.Models.List(new ModelListParams { Limit = 1000 }, limit.Token);
            var listed = new List<string>();
            await foreach (var model in page.Paginate(limit.Token))
            {
                listed.Add(model.ID);
            }

            var missing = WeibelModels.Selectable.FirstOrDefault(model => !listed.Any(id => WeibelModels.Matches(id, model)));
            return missing is null ? new(ApiKeyCheckOutcome.Valid) : new(ApiKeyCheckOutcome.ModelMissing, missing);
        }
        catch (AnthropicUnauthorizedException)
        {
            return new(ApiKeyCheckOutcome.Invalid);
        }
        catch (AnthropicForbiddenException)
        {
            return new(ApiKeyCheckOutcome.NoPermission);
        }
        catch (Exception exception) when (exception is AnthropicException or HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new(ApiKeyCheckOutcome.Unreachable);
        }
    }
}
