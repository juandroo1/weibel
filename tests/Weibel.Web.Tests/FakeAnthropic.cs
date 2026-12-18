using System.Net;
using System.Text;
using System.Text.Json;

using Weibel.Web.Accounts;

namespace Weibel.Web.Tests;

/// <summary>Anthropic for the check of a key (AK-3.1): fixed answers, records what was asked; never the network.</summary>
internal sealed class FakeAnthropic(Func<HttpRequestMessage, Task<HttpResponseMessage>> answer) : HttpMessageHandler
{
    public FakeAnthropic(Func<HttpRequestMessage, HttpResponseMessage> answer)
        : this(request => Task.FromResult(answer(request)))
    {
    }

    public List<(HttpMethod Method, string Path, string? Key)> Requests { get; } = [];

    /// <summary>A key Anthropic accepts with all three models.</summary>
    public const string ValidKey = "sk-ant-api03-ValidTestKey0123456789abcdefWXYZ";

    /// <summary>Accepts <see cref="ValidKey"/> and keys starting with it; 401 for every other key.</summary>
    public static FakeAnthropic Accepting(params string[] models) => new(request =>
        request.Headers.TryGetValues("x-api-key", out var keys) && keys.Single().StartsWith(ValidKey[..20], StringComparison.Ordinal)
            ? Models(models.Length == 0 ? [.. WeibelModels.Selectable] : models)
            : Error(HttpStatusCode.Unauthorized, "authentication_error"));

    public static HttpResponseMessage Models(params string[] ids)
    {
        var data = ids.Select(id => new { type = "model", id, display_name = id, created_at = "2026-11-01T00:00:00Z" }).ToArray();
        return Json(HttpStatusCode.OK, new { data, has_more = false, first_id = ids.FirstOrDefault(), last_id = ids.LastOrDefault() });
    }

    public static HttpResponseMessage Error(HttpStatusCode status, string type) =>
        Json(status, new { type = "error", error = new { type, message = "fake" } });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.Method, request.RequestUri!.AbsolutePath, request.Headers.TryGetValues("x-api-key", out var keys) ? keys.Single() : null));
        return await answer(request);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
}
