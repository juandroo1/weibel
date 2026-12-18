using System.Net;
using System.Security.Claims;
using System.Text;

using Bunit;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>The own API key in the account (spec 004, task 1.1; AK-3.1 to AK-3.5), against SQLite and a fake Anthropic, without network and cost.</summary>
public sealed class ApiKeyTests : IAsyncDisposable
{
    private const string Andrea = "andrea@example.ch";
    private const string Key = FakeAnthropic.ValidKey;
    private const string OtherKey = Key + "Neu1";

    private readonly RunFixture fixture = new();
    private readonly BunitContext context = new();
    private readonly FakeAnthropic anthropic = FakeAnthropic.Accepting();
    private WebFactory? web;

    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        if (web is not null)
        {
            await web.DisposeAsync();
        }

        await fixture.DisposeAsync();
    }

    private async Task<(ApiKeyStore Keys, ClaimsPrincipal Andrea)> StartAsync(HttpMessageHandler? answers = null)
    {
        web = AccountTestClient.Accounts(fixture, answers ?? anthropic);
        var user = await AccountTestClient.CreateAccountAsync(web, Andrea);
        return (web.Services.GetRequiredService<ApiKeyStore>(), await AccountAdminTests.PrincipalAsync(web, user));
    }

    private Task<WeibelUser?> UserAsync() => AccountTestClient.WithUsersAsync(web!, users => users.FindByEmailAsync(Andrea));

    private IRenderedComponent<ApiKeyCard> Render(ClaimsPrincipal user)
    {
        context.Services.AddSingleton(web!.Services.GetRequiredService<ApiKeyStore>());
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var card = context.Render<ApiKeyCard>(parameters => parameters.Add(card => card.User, user));
        card.WaitForAssertion(() => Assert.DoesNotContain("Wird geladen", card.Markup, StringComparison.Ordinal));
        return card;
    }

    private static void Submit(IRenderedComponent<ApiKeyCard> card, string key)
    {
        card.Find("#schluessel").Change(key);
        card.Find("form").Submit();
    }

    private static void Click(IRenderedComponent<ApiKeyCard> card, string text) =>
        card.FindAll("button").Single(button => button.TextContent.Trim() == text).Click();

    [Fact]
    public async Task A_valid_key_is_stored_encrypted_with_hint_and_date()
    {
        var (keys, andrea) = await StartAsync();

        var result = await keys.SaveAsync(andrea, "  " + Key[..20] + "\n" + Key[20..] + " ", Token);

        Assert.True(result.IsValid);
        Assert.Equal(Key, Assert.Single(anthropic.Requests).Key);
        var user = (await UserAsync())!;
        Assert.NotNull(user.ApiKeyProtected);
        Assert.DoesNotContain(Key, user.ApiKeyProtected, StringComparison.Ordinal);
        Assert.Equal(Key[^4..], user.ApiKeyHint);
        Assert.NotNull(user.ApiKeyCheckedAt);
        var state = await keys.StateAsync(andrea);
        Assert.Equal("sk-ant-…" + Key[^4..], state.Masked);
        Assert.False(state.Unreadable);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "authentication_error")]
    [InlineData(HttpStatusCode.Forbidden, "permission_error")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "api_error")]
    public async Task Only_a_valid_key_is_stored_and_a_failed_replacement_keeps_the_old_one(HttpStatusCode status, string type)
    {
        var refuseNext = false;
        var answers = new FakeAnthropic(request => refuseNext ? FakeAnthropic.Error(status, type) : FakeAnthropic.Models([.. WeibelModels.Selectable]));
        var (keys, andrea) = await StartAsync(answers);
        Assert.True((await keys.SaveAsync(andrea, Key, Token)).IsValid);

        refuseNext = true;
        var result = await keys.SaveAsync(andrea, OtherKey, Token);

        Assert.False(result.IsValid);
        Assert.Equal(Key[^4..], (await UserAsync())!.ApiKeyHint);
    }

    [Fact]
    public async Task A_key_without_a_model_is_not_stored()
    {
        var (keys, andrea) = await StartAsync(new FakeAnthropic(_ => FakeAnthropic.Models(WeibelModels.Sonnet)));

        var result = await keys.SaveAsync(andrea, Key, Token);

        Assert.Equal(ApiKeyCheckOutcome.ModelMissing, result.Outcome);
        Assert.Null((await UserAsync())!.ApiKeyProtected);
    }

    [Fact]
    public async Task Replacing_and_deleting()
    {
        var (keys, andrea) = await StartAsync();
        await keys.SaveAsync(andrea, Key, Token);

        Assert.True((await keys.SaveAsync(andrea, OtherKey, Token)).IsValid);
        Assert.Equal("Neu1", (await UserAsync())!.ApiKeyHint);

        await keys.DeleteAsync(andrea);
        var user = (await UserAsync())!;
        Assert.Null(user.ApiKeyProtected);
        Assert.Null(user.ApiKeyHint);
        Assert.Null(user.ApiKeyCheckedAt);
        Assert.False((await keys.StateAsync(andrea)).Present);
    }

    [Fact]
    public async Task A_key_that_can_no_longer_be_read_asks_to_store_it_again()
    {
        var (keys, andrea) = await StartAsync();
        await keys.SaveAsync(andrea, Key, Token);
        await AccountTestClient.WithUsersAsync(web!, async users =>
        {
            var user = (await users.FindByEmailAsync(Andrea))!;
            user.ApiKeyProtected = "CfDJ8-aus-einem-verlorenen-Schluesselring";
            return await users.UpdateAsync(user);
        });

        Assert.True((await keys.StateAsync(andrea)).Unreadable);
        var card = Render(andrea);
        Assert.Equal(ApiKeyCard.Unreadable, card.Find("[data-testid=schluessel-unlesbar]").TextContent.Trim());
    }

    [Fact]
    public async Task The_key_appears_nowhere_in_plain_text_not_in_files_pages_spans_or_markup()
    {
        using var recorder = new ActivityRecorder(AccountTelemetry.SourceName);
        var (keys, andrea) = await StartAsync();
        var client = new AccountTestClient(web!);
        await client.SignedInAsync(Andrea);

        var card = Render(andrea);
        Submit(card, Key);
        card.WaitForAssertion(() => Assert.NotNull(card.Find("[data-testid=schluessel-maskiert]")));
        var page = await client.PageAsync("/konto");

        Assert.DoesNotContain(Key, card.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, page, StringComparison.Ordinal);
        Assert.Contains("sk-ant-…" + Key[^4..], page, StringComparison.Ordinal);
        Assert.All(recorder.Completed, span => Assert.All(span.TagObjects, tag => Assert.DoesNotContain(Key, tag.Value?.ToString() ?? string.Empty, StringComparison.Ordinal)));

        // Every file of the data directory: database (with journal) and key ring.
        await web!.DisposeAsync();
        web = null;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var needle = Encoding.UTF8.GetBytes(Key[7..]);
        var files = fixture.Data.EnumerateFiles("*", SearchOption.AllDirectories).ToList();
        Assert.Contains(files, file => file.Name == WeibelDbContext.FileName);
        Assert.All(files, file => Assert.True(File.ReadAllBytes(file.FullName).AsSpan().IndexOf(needle) < 0, file.Name));
    }

    [Fact]
    public async Task Saving_deleting_and_a_rejected_key_are_spans_without_the_key()
    {
        using var recorder = new ActivityRecorder(AccountTelemetry.SourceName);
        var refuse = false;
        var (keys, andrea) = await StartAsync(new FakeAnthropic(_ => refuse ? FakeAnthropic.Error(HttpStatusCode.Unauthorized, "authentication_error") : FakeAnthropic.Models([.. WeibelModels.Selectable])));
        var user = (await UserAsync())!;

        await keys.SaveAsync(andrea, Key, Token);
        refuse = true;
        await keys.SaveAsync(andrea, OtherKey, Token);
        await keys.DeleteAsync(andrea);

        // Only the spans of this account: other tests run at the same time.
        var spans = recorder.Completed.Where(span => Equals(span.GetTagItem(AccountTelemetry.AccountTag), AccountTelemetry.Pseudonym(user.Id))).ToList();

        Assert.Equal([AccountTelemetry.ApiKeySaved, AccountTelemetry.ApiKeyRejected, AccountTelemetry.ApiKeyDeleted], spans.Select(span => span.OperationName));
        Assert.Equal("invalid", spans[1].GetTagItem(AccountTelemetry.OutcomeTag));
        Assert.All(spans, span =>
        {
            Assert.Equal(AccountTelemetry.Pseudonym(user.Id), span.GetTagItem(AccountTelemetry.AccountTag));
            Assert.All(span.TagObjects, tag => Assert.DoesNotContain("sk-ant", tag.Value?.ToString() ?? string.Empty, StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task The_card_saves_a_key_shows_it_masked_and_clears_the_field()
    {
        var (_, andrea) = await StartAsync();
        var card = Render(andrea);
        Assert.Equal("password", card.Find("#schluessel").GetAttribute("type"));
        Assert.Equal("off", card.Find("#schluessel").GetAttribute("autocomplete"));

        Submit(card, Key);

        card.WaitForAssertion(() => Assert.Equal(ApiKeyCard.Saved, card.Find("[data-testid=schluessel-meldung]").TextContent.Trim()));
        Assert.Equal("sk-ant-…" + Key[^4..], card.Find("[data-testid=schluessel-maskiert]").TextContent);
        Assert.StartsWith("geprüft am ", card.Find("[data-testid=schluessel-geprueft]").TextContent, StringComparison.Ordinal);
        Assert.Empty(card.FindAll("#schluessel"));
        Assert.Empty(Blocklist.Words(card.Markup));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "authentication_error", "ungültig")]
    [InlineData(HttpStatusCode.Forbidden, "permission_error", "keine Berechtigung")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "api_error", "Später erneut versuchen")]
    public async Task The_card_explains_a_refused_key_and_stores_nothing(HttpStatusCode status, string type, string words)
    {
        var (_, andrea) = await StartAsync(new FakeAnthropic(_ => FakeAnthropic.Error(status, type)));
        var card = Render(andrea);

        Submit(card, Key);

        card.WaitForAssertion(() => Assert.Contains(words, card.Find("[data-testid=schluessel-meldung]").TextContent, StringComparison.Ordinal));
        Assert.Empty(card.FindAll("[data-testid=schluessel-maskiert]"));
        Assert.Equal(string.Empty, card.Find("#schluessel").GetAttribute("value") ?? string.Empty);
        Assert.Null((await UserAsync())!.ApiKeyProtected);
        Assert.Empty(Blocklist.Words(card.Markup));
    }

    [Fact]
    public async Task The_card_names_a_missing_model()
    {
        var (_, andrea) = await StartAsync(new FakeAnthropic(_ => FakeAnthropic.Models(WeibelModels.Haiku, WeibelModels.Sonnet)));
        var card = Render(andrea);

        Submit(card, Key);

        card.WaitForAssertion(() => Assert.Equal(
            "Mit diesem API-Schlüssel ist das Modell Opus 5.5 nicht verfügbar.",
            card.Find("[data-testid=schluessel-meldung]").TextContent.Trim()));
    }

    [Fact]
    public async Task The_card_replaces_and_deletes_after_asking()
    {
        var (keys, andrea) = await StartAsync();
        await keys.SaveAsync(andrea, Key, Token);
        var card = Render(andrea);

        Click(card, "Ersetzen");
        Submit(card, OtherKey);
        card.WaitForAssertion(() => Assert.Equal("sk-ant-…Neu1", card.Find("[data-testid=schluessel-maskiert]").TextContent));

        Click(card, "Löschen");
        var question = card.Find("[role=alertdialog]");
        Assert.Contains("kein Briefing starten", question.TextContent, StringComparison.Ordinal);
        card.FindAll("[role=alertdialog] button").Single(button => button.TextContent.Trim() == "Behalten").Click();
        Assert.NotNull(card.Find("[data-testid=schluessel-maskiert]"));

        Click(card, "Löschen");
        card.FindAll("[role=alertdialog] button").Single(button => button.TextContent.Trim() == "Ja, löschen").Click();
        card.WaitForAssertion(() => Assert.Equal(ApiKeyCard.Deleted, card.Find("[data-testid=schluessel-meldung]").TextContent.Trim()));
        Assert.NotNull(card.Find("#schluessel"));
        Assert.Null((await UserAsync())!.ApiKeyProtected);
    }

    [Fact]
    public void The_console_log_filters_keys_in_messages_and_exceptions()
    {
        using var output = new StringWriter();
        var entry = new LogEntry<string>(LogLevel.Error, "Weibel.Test", new EventId(7), "Abruf mit " + Key, new InvalidOperationException("abgelehnt: " + Key), (state, _) => state);

        new RedactingConsoleFormatter().Write(entry, null, output);

        var text = output.ToString();
        Assert.StartsWith("fail: Weibel.Test[7]", text, StringComparison.Ordinal);
        Assert.Contains("Abruf mit sk-ant-***", text, StringComparison.Ordinal);
        Assert.Contains("abgelehnt: sk-ant-***", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, text, StringComparison.Ordinal);
    }
}
