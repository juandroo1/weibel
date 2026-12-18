using System.Net;

using AngleSharp.Html.Parser;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>
/// The web UI in the mode accounts, driven like a browser without script: pages with GET, forms with their hidden
/// fields (antiforgery token, <c>_handler</c>) as POST, cookies kept, no redirect followed.
/// </summary>
internal sealed class AccountTestClient
{
    public const string Password = "ein langes Passwort 42";

    public AccountTestClient(WebFactory web)
    {
        Web = web;
        Http = web.CreateDefaultClient(new CookieContainerHandler(Cookies));
    }

    public CookieContainer Cookies { get; } = new();

    public WebFactory Web { get; }

    public HttpClient Http { get; }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static WebFactory Accounts(RunFixture fixture) => new(fixture, (WebAuth.Variable, "accounts"));

    /// <summary>Accounts with a fake Anthropic for the check of keys.</summary>
    public static WebFactory Accounts(RunFixture fixture, HttpMessageHandler anthropic) => new(fixture, (WebAuth.Variable, "accounts")) { Anthropic = anthropic };

    public async Task<string> PageAsync(string path)
    {
        using var response = await Http.GetAsync(path, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Token).Decoded();
    }

    /// <summary>Fills the form of the page (the one whose action ends with <paramref name="action"/>, else the one with a <c>_handler</c>) and sends it.</summary>
    public async Task<HttpResponseMessage> SubmitAsync(string path, IReadOnlyDictionary<string, string> fields, string? action = null)
    {
        var form = FormOf(await PageAsync(path), action);
        var fieldsOfPage = Hidden(form);
        foreach (var (name, value) in fields)
        {
            AssertField(form, name);
            fieldsOfPage[name] = value;
        }

        return await Http.PostAsync(action ?? path, new FormUrlEncodedContent(fieldsOfPage), Token);
    }

    public static Dictionary<string, string> HiddenFields(string html, string? action = null) => Hidden(FormOf(html, action));

    private static AngleSharp.Dom.IElement FormOf(string html, string? action) =>
        new HtmlParser().ParseDocument(html).QuerySelectorAll("form").Single(form => action is null
            ? form.QuerySelector("input[name=_handler]") is not null
            : (form.GetAttribute("action") ?? string.Empty).EndsWith(action.TrimStart('/'), StringComparison.Ordinal));

    /// <summary>
    /// A field the test sends must be in the form as the browser would send it: a name that only the test knows would
    /// hide a page whose field has another name (spec 004, task 2.2: the code of the app arrived empty).
    /// </summary>
    private static void AssertField(AngleSharp.Dom.IElement form, string name) =>
        Assert.True(
            form.QuerySelectorAll("input[name], select[name], textarea[name]").Any(field => field.GetAttribute("name") == name),
            $"Das Formular hat kein Feld «{name}»; es hat: {string.Join(", ", form.QuerySelectorAll("[name]").Select(field => field.GetAttribute("name")))}");

    /// <summary>Fills the form with the name <paramref name="formName"/> of a page with several forms and sends it.</summary>
    public async Task<HttpResponseMessage> SubmitFormAsync(string path, string formName, IReadOnlyDictionary<string, string>? fields = null)
    {
        var document = new HtmlParser().ParseDocument(await PageAsync(path));
        var form = document.QuerySelectorAll("form").Single(form => form.QuerySelector("input[name=_handler]")?.GetAttribute("value") == formName);
        var fieldsOfPage = Hidden(form);
        foreach (var (name, value) in fields ?? new Dictionary<string, string>())
        {
            AssertField(form, name);
            fieldsOfPage[name] = value;
        }

        return await Http.PostAsync(path, new FormUrlEncodedContent(fieldsOfPage), Token);
    }

    private static Dictionary<string, string> Hidden(AngleSharp.Dom.IElement form) =>
        form.QuerySelectorAll("input[type=hidden]").ToDictionary(input => input.GetAttribute("name")!, input => input.GetAttribute("value") ?? string.Empty);

    public Task<HttpResponseMessage> SignInAsync(string email, string password = Password, string path = AccountStore.SignInPath) =>
        SubmitAsync(path, new Dictionary<string, string> { ["Input.Email"] = email, ["Input.Password"] = password });

    public async Task SignedInAsync(string email, string password = Password)
    {
        using var response = await SignInAsync(email, password);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    public Task<HttpResponseMessage> SignOutAsync() =>
        SubmitAsync("/konto", new Dictionary<string, string>(), AccountPipeline.SignOutPath);

    /// <summary>The value of the session cookie, null without a session.</summary>
    public string? SessionCookie => Cookies.GetCookies(Http.BaseAddress!)[AccountStore.CookieName]?.Value;

    /// <summary>Another client with only a copy of a session cookie, as someone who copied it.</summary>
    public static HttpClient WithCookie(WebFactory web, string sessionCookie)
    {
        var client = web.CreateDefaultClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{AccountStore.CookieName}={sessionCookie}");
        return client;
    }

    public static async Task<WeibelUser> CreateAccountAsync(WebFactory web, string email, string password = Password, bool admin = false, bool mustChange = false)
    {
        await using var scope = web.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
        var user = new WeibelUser { UserName = email, Email = email, CreatedAt = RunFixture.Now, MustChangePassword = mustChange };
        var result = await users.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
        Assert.True((await users.AddToRoleAsync(user, admin ? WeibelRoles.Administrator : WeibelRoles.User)).Succeeded);
        return user;
    }

    public static async Task<T> WithUsersAsync<T>(WebFactory web, Func<UserManager<WeibelUser>, Task<T>> action)
    {
        await using var scope = web.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>());
    }
}

/// <summary>Blazor writes characters outside ASCII in dynamic text as references (<c>&amp;#xFC;</c>); tests compare the text.</summary>
internal static class HtmlText
{
    public static async Task<string> Decoded(this Task<string> html) => WebUtility.HtmlDecode(await html);
}
