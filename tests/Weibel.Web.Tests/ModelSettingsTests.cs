using System.Security.Claims;

using Bunit;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Mcp;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Components.Account;
using Weibel.Web.Components.Pages;
using Weibel.Web.Health;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;

namespace Weibel.Web.Tests;

/// <summary>Model and cost limit in the account and in the form (spec 004, task 1.2; AK-4.1 to AK-4.3, AK-4.6), without cost.</summary>
public sealed class ModelSettingsTests : IAsyncDisposable
{
    private const string Andrea = "andrea@example.ch";
    private const string Limit = "WEIBEL_WEB_MAX_COST_USD_LIMIT";

    private readonly RunFixture fixture = new();
    private readonly BunitContext context = new();
    private WebFactory? web;
    private RunCoordinator? coordinator;

    public async ValueTask DisposeAsync()
    {
        await context.DisposeAsync();
        if (coordinator is not null)
        {
            await coordinator.StopAsync(CancellationToken.None);
            coordinator.Dispose();
        }

        if (web is not null)
        {
            await web.DisposeAsync();
        }

        await fixture.DisposeAsync();
    }

    private async Task<(AccountSettings Settings, ClaimsPrincipal Andrea)> StartAsync(params (string Name, string? Value)[] more)
    {
        web = new WebFactory(fixture, [(WebAuth.Variable, "accounts"), .. more]);
        var user = await AccountTestClient.CreateAccountAsync(web, Andrea);
        return (web.Services.GetRequiredService<AccountSettings>(), await AccountAdminTests.PrincipalAsync(web, user));
    }

    private Task<WeibelUser?> UserAsync() => AccountTestClient.WithUsersAsync(web!, users => users.FindByEmailAsync(Andrea));

    private void Authorize(ClaimsPrincipal user) =>
        context.AddAuthorization().SetAuthorized(Andrea).SetClaims([.. user.Claims.Where(claim => claim.Type == ClaimTypes.NameIdentifier)]);

    private IRenderedComponent<ModelCard> RenderCard(ClaimsPrincipal user)
    {
        context.Services.AddSingleton(web!.Services.GetRequiredService<AccountSettings>());
        var card = context.Render<ModelCard>(parameters => parameters.Add(card => card.User, user));
        card.WaitForAssertion(() => Assert.DoesNotContain("Wird geladen", card.Markup, StringComparison.Ordinal));
        return card;
    }

    private static Task Choose(IRenderedComponent<ModelCard> card, string model) =>
        card.InvokeAsync(() => card.Find($"[data-model='{model}'] input[type=radio]").ChangeAsync(new ChangeEventArgs { Value = model }));

    private static Task Cost(IRenderedComponent<ModelCard> card, string value) =>
        card.InvokeAsync(() => card.Find("#kostenlimit").ChangeAsync(new ChangeEventArgs { Value = value }));

    private static Task Save(IRenderedComponent<ModelCard> card) => card.InvokeAsync(() => card.Find("form").SubmitAsync());

    [Fact]
    public async Task New_accounts_have_sonnet_and_the_cost_limit_of_the_server()
    {
        var (settings, andrea) = await StartAsync();

        var current = await settings.GetAsync(andrea);

        Assert.Equal(WeibelModels.Sonnet, current.Model);
        Assert.Equal(web!.Services.GetRequiredService<WebSettings>().Weibel.Budget.MaxCostUsd, current.MaxCostUsd);
        Assert.False(current.OwnCost);
        Assert.Equal(5.00m, settings.Limit);
    }

    [Fact]
    public async Task A_valid_choice_is_saved_and_a_span_names_the_model()
    {
        using var recorder = new ActivityRecorder(AccountTelemetry.SourceName);
        var (settings, andrea) = await StartAsync();

        Assert.True((await settings.SaveAsync(andrea, WeibelModels.Haiku, 0.5m)).Succeeded);

        var current = await settings.GetAsync(andrea);
        Assert.Equal(WeibelModels.Haiku, current.Model);
        Assert.Equal(0.50m, current.MaxCostUsd);
        Assert.True(current.OwnCost);
        var user = (await UserAsync())!;
        var span = Assert.Single(recorder.Completed, span => Equals(span.GetTagItem(AccountTelemetry.AccountTag), AccountTelemetry.Pseudonym(user.Id)));
        Assert.Equal(AccountTelemetry.SettingsChanged, span.OperationName);
        Assert.Equal(WeibelModels.Haiku, span.GetTagItem(AccountTelemetry.ModelTag));
    }

    [Theory]
    [InlineData(WeibelModels.Sonnet, "0.09", false)]
    [InlineData(WeibelModels.Sonnet, "5.01", false)]
    [InlineData(WeibelModels.Sonnet, "0.10", true)]
    [InlineData(WeibelModels.Sonnet, "5.00", true)]
    [InlineData(WeibelModels.Opus, "2.99", false)]
    [InlineData(WeibelModels.Opus, "3.00", true)]
    [InlineData("claude-fable-5-2", "1.00", false)]
    public async Task Only_choices_within_the_bounds_are_saved_opus_from_3_usd(string model, string cost, bool saved)
    {
        var (settings, andrea) = await StartAsync();

        var result = await settings.SaveAsync(andrea, model, decimal.Parse(cost, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(saved, result.Succeeded);
        Assert.Equal(saved, (await UserAsync())!.MaxCostUsd is not null);
        if (model == WeibelModels.Opus && !saved)
        {
            Assert.Equal(AccountSettings.OpusNeedsMore, result.CostError);
        }
    }

    [Fact]
    public async Task Below_3_usd_upper_bound_opus_cannot_be_chosen_and_the_server_limit_is_capped()
    {
        var (settings, andrea) = await StartAsync((Limit, "2.00"), ("WEIBEL_BUDGET_MAX_COST_USD", "4.00"));

        Assert.False(settings.OpusPossible);
        Assert.Equal(2.00m, (await settings.GetAsync(andrea)).MaxCostUsd);
        var result = await settings.SaveAsync(andrea, WeibelModels.Opus, 2.00m);
        Assert.False(result.Succeeded);
        Assert.NotNull(result.ModelError);

        var card = RenderCard(andrea);
        Assert.NotNull(card.Find("[data-model='claude-opus-5-5'] input[disabled]"));
        Assert.NotNull(card.Find("[data-testid=opus-nicht-waehlbar]"));
    }

    [Fact]
    public async Task An_unknown_model_in_the_database_falls_back_to_sonnet()
    {
        var (settings, andrea) = await StartAsync();
        await AccountTestClient.WithUsersAsync(web!, async users =>
        {
            var user = (await users.FindByEmailAsync(Andrea))!;
            user.Model = "claude-alt-1";
            return await users.UpdateAsync(user);
        });

        Assert.Equal(WeibelModels.Sonnet, (await settings.GetAsync(andrea)).Model);
    }

    [Fact]
    public void The_upper_bound_of_the_cost_limit_is_checked_at_start()
    {
        var configuration = TestConfiguration.From(new Dictionary<string, string?> { [Limit] = "0.05" });

        var exception = Assert.Throws<Weibel.Core.WeibelConfigurationException>(() => WebSettings.Load(configuration, inContainer: false));

        Assert.Contains("WEIBEL_WEB_MAX_COST_USD_LIMIT muss zwischen 0.10 und 50 liegen.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_card_shows_the_three_models_with_their_texts_and_sonnet_chosen()
    {
        var (_, andrea) = await StartAsync();

        var card = RenderCard(andrea);

        foreach (var model in WeibelModels.Selectable)
        {
            var choice = card.Find($"[data-model='{model}']");
            Assert.Contains(WeibelModels.DisplayName(model), choice.TextContent, StringComparison.Ordinal);
            Assert.Contains(WeibelModels.Description(model), choice.TextContent, StringComparison.Ordinal);
        }

        Assert.True(card.Find($"[data-model='{WeibelModels.Sonnet}'] input").HasAttribute("checked"));
        Assert.NotNull(card.Find("[data-testid=kostenlimit-server]"));
        Assert.Empty(Blocklist.Words(card.Markup));
    }

    /// <summary>One main action per page (AK-2.2 of spec 003): without a key it is the key, «Speichern» stays secondary.</summary>
    [Fact]
    public async Task Saving_the_model_is_the_main_action_only_once_a_key_is_stored()
    {
        var (_, andrea) = await StartAsync();

        var card = RenderCard(andrea);
        Assert.Contains("knopf-neben", card.Find("button[type=submit]").ClassName, StringComparison.Ordinal);
        Assert.DoesNotContain("Empfohlen.", card.Find($"[data-model='{WeibelModels.Sonnet}']").TextContent, StringComparison.Ordinal);

        card.Render(parameters => parameters.Add(card => card.HasKey, true));
        Assert.Contains("knopf-haupt", card.Find("button[type=submit]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choosing_opus_raises_the_cost_limit_to_3_usd_and_saves()
    {
        var (_, andrea) = await StartAsync();
        var card = RenderCard(andrea);

        await Choose(card, WeibelModels.Opus);

        Assert.Equal("3.00", card.Find("#kostenlimit").GetAttribute("value"));
        Assert.Contains("auf 3.00 USD erhöht", card.Find("#kostenlimit-erhoeht").TextContent, StringComparison.Ordinal);
        await Save(card);
        card.WaitForAssertion(() => Assert.NotNull(card.Find("[data-testid=modell-meldung]")));
        var user = (await UserAsync())!;
        Assert.Equal(WeibelModels.Opus, user.Model);
        Assert.Equal(3.00m, user.MaxCostUsd);
        Assert.Empty(card.FindAll("[data-testid=kostenlimit-server]"));
    }

    [Theory]
    [InlineData("2,5", "mindestens 3.00 USD")]
    [InlineData("viel", "Bitte einen Betrag")]
    [InlineData("7", "zwischen 0.10 und 5.00")]
    public async Task A_wrong_cost_limit_is_explained_at_the_field_and_nothing_is_saved(string cost, string words)
    {
        var (_, andrea) = await StartAsync();
        var card = RenderCard(andrea);
        await Choose(card, WeibelModels.Opus);

        await Cost(card, cost);
        await Save(card);

        card.WaitForAssertion(() => Assert.Contains(words, card.Find("#kostenlimit-fehler").TextContent, StringComparison.Ordinal));
        Assert.Equal("true", card.Find("#kostenlimit").GetAttribute("aria-invalid"));
        Assert.Contains("kostenlimit-fehler", card.Find("#kostenlimit").GetAttribute("aria-describedby"), StringComparison.Ordinal);
        Assert.Null((await UserAsync())!.MaxCostUsd);
    }

    [Fact]
    public async Task A_cost_limit_with_a_comma_is_read()
    {
        var (_, andrea) = await StartAsync();
        var card = RenderCard(andrea);

        await Cost(card, "2,40");
        await Save(card);

        card.WaitForAssertion(() => Assert.NotNull(card.Find("[data-testid=modell-meldung]")));
        Assert.Equal(2.40m, (await UserAsync())!.MaxCostUsd);
    }

    private IRenderedComponent<NewRun> RenderForm(ClaimsPrincipal? user)
    {
        coordinator ??= RunCoordinatorTests.Coordinator(fixture);
        context.Services.AddSingleton(coordinator);
        context.Services.AddSingleton(fixture.Store);
        context.Services.AddSingleton(new RunOverview(fixture.Store, coordinator));
        context.Services.AddSingleton(WebSettings.Load(TestConfiguration.From(fixture.Variables()), inContainer: false));
        context.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.FromHours(1))));
        context.Services.AddSingleton(new McpServerCheck(fixture.Http));
        context.Services.AddSingleton<McpStatus>();
        context.Services.AddSingleton(FakeModelReadiness.Ready());
        context.Services.AddSingleton<LlmStatus>();
        if (user is not null)
        {
            context.Services.AddSingleton(web!.Services.GetRequiredService<AccountSettings>());
            context.Services.AddSingleton(web.Services.GetRequiredService<PersonalRuns>());
            Authorize(user);
        }

        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var page = context.Render<NewRun>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-server]").Count), TimeSpan.FromSeconds(20));
        return page;
    }

    private static async Task FillAndSubmit(IRenderedComponent<NewRun> page, string model)
    {
        await page.InvokeAsync(() => page.Find("#datum").ChangeAsync(new ChangeEventArgs { Value = "2027-03-02" }));
        await page.InvokeAsync(() => page.Find("#startort").ChangeAsync(new ChangeEventArgs { Value = "Muri bei Bern" }));
        await page.InvokeAsync(() => page.Find("#thema").ChangeAsync(new ChangeEventArgs { Value = "Ausbau Bahninfrastruktur" }));
        await page.InvokeAsync(() => page.Find("#modell").ChangeAsync(new ChangeEventArgs { Value = model }));
        await page.InvokeAsync(() => page.Find("form").SubmitAsync());
    }

    [Fact]
    public async Task The_form_offers_the_model_of_the_account_and_its_text()
    {
        var (settings, andrea) = await StartAsync();
        await settings.SaveAsync(andrea, WeibelModels.Haiku, 1.00m);

        var page = RenderForm(andrea);

        Assert.Contains("Modell", page.Find("#weitere-angaben summary").TextContent, StringComparison.Ordinal);
        Assert.Equal(WeibelModels.Haiku, page.Find("#modell").GetAttribute("value"));
        Assert.Contains("(aus deinem Konto)", page.Find($"#modell option[value='{WeibelModels.Haiku}']").TextContent, StringComparison.Ordinal);
        Assert.Contains(WeibelModels.Description(WeibelModels.Haiku), page.Find("#modell-hinweis").TextContent, StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Find("[data-testid=modell-wahl]").OuterHtml));
    }

    [Fact]
    public async Task Opus_with_a_cost_limit_below_3_usd_starts_nothing_and_points_to_the_account()
    {
        var (_, andrea) = await StartAsync();
        var page = RenderForm(andrea);

        await FillAndSubmit(page, WeibelModels.Opus);

        page.WaitForAssertion(() => Assert.Equal(NewRun.OpusNeedsMore + " Zum Konto", page.Find("[data-testid=modell-fehler]").TextContent.Trim()));
        Assert.Equal("true", page.Find("#modell").GetAttribute("aria-invalid"));
        Assert.Empty(coordinator!.ActiveRuns);
        Assert.False(Directory.Exists(fixture.Store.RunsDirectory) && Directory.EnumerateDirectories(fixture.Store.RunsDirectory).Any());
    }

    [Fact]
    public async Task Sonnet_within_the_cost_limit_starts_the_briefing()
    {
        var (_, andrea) = await StartAsync();
        await StoreKeyAsync();
        var page = RenderForm(andrea);

        await FillAndSubmit(page, WeibelModels.Sonnet);

        var navigation = context.Services.GetRequiredService<NavigationManager>();
        page.WaitForAssertion(() => Assert.Matches("/runs/[^/]+$", navigation.Uri));
        Assert.Empty(page.FindAll("[data-testid=modell-fehler]"));
    }

    private Task StoreKeyAsync() => AccountTestClient.WithUsersAsync(web!, async users =>
    {
        var user = (await users.FindByEmailAsync(Andrea))!;
        user.ApiKeyProtected = web!.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(ApiKeyStore.Purpose).Protect("sk-ant-api03-FormTestKey0123456789abcdefWXYZ");
        user.ApiKeyHint = "WXYZ";
        return await users.UpdateAsync(user);
    });

    private static AngleSharp.Dom.IElement ModelLine(IRenderedComponent<NewRun> page) =>
        page.FindAll("[data-testid=bereit] [data-readiness] li").Last();

    [Fact]
    public async Task With_a_key_the_language_model_is_ready_with_the_model_of_the_form()
    {
        var (_, andrea) = await StartAsync();
        await StoreKeyAsync();
        var page = RenderForm(andrea);

        Assert.Equal("ready", ModelLine(page).GetAttribute("data-state"));
        Assert.Equal("Sonnet 5.5, dein Schlüssel", ModelLine(page).QuerySelector("[data-testid=bereit-notiz]")!.TextContent.Trim());
        Assert.False(page.Find("button[type=submit]").HasAttribute("disabled"));

        await page.InvokeAsync(() => page.Find("#modell").ChangeAsync(new ChangeEventArgs { Value = WeibelModels.Haiku }));

        Assert.Equal("Haiku 5.5, dein Schlüssel", ModelLine(page).QuerySelector("[data-testid=bereit-notiz]")!.TextContent.Trim());
        Assert.Contains("Haiku 5.5 für alle Schritte", page.Find("[data-testid=technisch]").TextContent, StringComparison.Ordinal);
        Assert.Empty(Blocklist.Words(page.Find("[data-testid=bereit]").OuterHtml));
    }

    [Fact]
    public async Task Without_a_key_the_start_is_blocked_with_the_way_to_the_account()
    {
        var (_, andrea) = await StartAsync();

        var page = RenderForm(andrea);

        Assert.Equal("not-ready", ModelLine(page).GetAttribute("data-state"));
        Assert.Contains(PersonalRuns.NoKeyMessage, ModelLine(page).TextContent, StringComparison.Ordinal);
        Assert.Equal("konto", ModelLine(page).QuerySelector("a")!.GetAttribute("href"));
        Assert.True(page.Find("button[type=submit]").HasAttribute("disabled"));
        var notice = page.Find("#kein-start");
        Assert.Contains(PersonalRuns.NoKeyMessage, notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("konto", notice.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(Blocklist.Words(page.Find("[data-testid=bereit]").OuterHtml));
    }

    [Fact]
    public async Task Without_accounts_the_form_has_no_choice_of_model()
    {
        var page = RenderForm(null);

        Assert.Empty(page.FindAll("#modell"));
        Assert.DoesNotContain("Modell", page.Find("#weitere-angaben summary").TextContent, StringComparison.Ordinal);
    }
}
