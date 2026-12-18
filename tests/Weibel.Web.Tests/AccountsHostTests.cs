using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Health;
using Weibel.Web.Hosting;

namespace Weibel.Web.Tests;

/// <summary>The mode accounts (spec 004, task 0.2): database, roles, key ring, health and the fallback policy, without cost.</summary>
public class AccountsHostTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static WebFactory Accounts(RunFixture fixture) => new(fixture, (WebAuth.Variable, "accounts"));

    private static HttpClient NoRedirects(WebFactory web) => web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task The_start_creates_the_database_with_both_roles_and_the_key_ring_in_the_data_directory()
    {
        await using var fixture = new RunFixture();
        await using var web = Accounts(fixture);
        _ = web.CreateClient();

        Assert.True(File.Exists(Path.Combine(fixture.Data.FullName, WeibelDbContext.FileName)));
        await using var scope = web.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<WeibelDbContext>();
        Assert.Empty(await database.Database.GetPendingMigrationsAsync(Token));
        Assert.Equal(["Administrator", "Benutzer"], (await database.Roles.Select(role => role.Name).ToListAsync(Token)).Order());

        // Data Protection writes its first key on first use (antiforgery of the sign-in page).
        await web.CreateClient().GetStringAsync(AccountStore.SignInPath, Token);
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(fixture.Data.FullName, AccountStore.KeysFolder), "key-*.xml"));
    }

    [Fact]
    public async Task A_second_start_with_the_same_database_keeps_accounts_and_roles()
    {
        await using var fixture = new RunFixture();
        await using (var first = Accounts(fixture))
        {
            _ = first.CreateClient();
            await using var scope = first.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
            Assert.True((await users.CreateAsync(new WeibelUser { UserName = "andrea@example.ch", Email = "andrea@example.ch", CreatedAt = RunFixture.Now })).Succeeded);
        }

        await using var second = Accounts(fixture);
        _ = second.CreateClient();
        await using var again = second.Services.CreateAsyncScope();
        var user = await again.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>().FindByEmailAsync("andrea@example.ch");

        Assert.NotNull(user);
        Assert.Equal(WeibelUser.DefaultModel, user.Model);
        Assert.Null(user.MaxCostUsd);
        Assert.Equal(2, await again.ServiceProvider.GetRequiredService<WeibelDbContext>().Roles.CountAsync(Token));
    }

    [Fact]
    public async Task Health_is_healthy_without_the_cli_since_each_person_brings_key_and_model()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture, (WebAuth.Variable, "accounts")) { Model = FakeModelReadiness.MissingInContainer() };

        using var response = await NoRedirects(web).GetAsync(HealthEndpoint.Path, Token);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.All(body.GetProperty("servers").EnumerateArray(), server => Assert.Equal("Healthy", server.GetProperty("status").GetString()));
        Assert.Equal("Healthy", body.GetProperty("llm").GetProperty("status").GetString());
        Assert.Equal(HealthEndpoint.PerPerson, body.GetProperty("llm").GetProperty("description").GetString());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/runs")]
    [InlineData("/runs/20261203-090000-abcd")]
    [InlineData("/runs/20261203-090000-abcd/briefing.md")]
    [InlineData("/gibt-es-nicht")]
    public async Task Without_sign_in_every_page_and_download_leads_to_the_sign_in(string path)
    {
        await using var fixture = new RunFixture();
        await using var web = Accounts(fixture);

        using var response = await NoRedirects(web).GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(AccountStore.SignInPath, response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task The_sign_in_page_styles_and_scripts_load_without_sign_in_and_show_no_briefings()
    {
        await using var fixture = new RunFixture();
        await using var web = Accounts(fixture);
        await AccountTestClient.CreateAccountAsync(web, "andrea@example.ch");
        var client = NoRedirects(web);

        using var page = await client.GetAsync(AccountStore.SignInPath, Token);
        var html = await page.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("<title>Anmelden – Weibel</title>", html, StringComparison.Ordinal);
        Assert.Contains("autocomplete=\"current-password\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Hauptnavigation", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"runs\"", html, StringComparison.Ordinal);
        Assert.Matches("<link rel=\"stylesheet\" href=\"(css/app[^\"]*\\.css)\"", html);

        var css = System.Text.RegularExpressions.Regex.Match(html, "href=\"(css/app[^\"]*\\.css)\"").Groups[1].Value;
        using var style = await client.GetAsync("/" + css, Token);
        Assert.Equal(HttpStatusCode.OK, style.StatusCode);
    }

    [Fact]
    public async Task Without_accounts_the_sign_in_page_leads_to_the_start_page()
    {
        await using var fixture = new RunFixture();
        await using var web = new WebFactory(fixture);

        using var response = await NoRedirects(web).GetAsync(AccountStore.SignInPath, Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.AbsolutePath);
        Assert.False(File.Exists(Path.Combine(fixture.Data.FullName, WeibelDbContext.FileName)));
    }

    [Fact]
    public void The_model_has_no_changes_without_a_migration()
    {
        using var database = new WeibelDbContext(new DbContextOptionsBuilder<WeibelDbContext>().UseSqlite("Data Source=:memory:").Options);

        Assert.False(database.Database.HasPendingModelChanges(), "Modell geändert: dotnet ef migrations add <Name> --project src/Weibel.Web --output-dir Accounts/Migrations");
    }
}
