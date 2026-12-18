using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Weibel.Core.Budget;
using Weibel.Core.Requests;
using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>Only the own briefings with accounts (spec 004, task 1.4; AK-6.1 to AK-6.3), over HTTP like a browser, without cost.</summary>
public sealed class OwnBriefingsTests : IAsyncDisposable
{
    private const string Andrea = "andrea@example.ch";
    private const string Beat = "beat@example.ch";
    private const string Admin = "admin@example.ch";

    private readonly RunFixture fixture = new();
    private readonly WebFactory web;
    private WeibelUser andrea = default!;
    private WeibelUser beat = default!;

    public OwnBriefingsTests() => web = AccountTestClient.Accounts(fixture);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await web.DisposeAsync();
        await fixture.DisposeAsync();
    }

    private async Task<RunId> SaveAsync(string subject, RunStatus status, string? owner, int minutesAgo)
    {
        var runId = RunId.New(TimeProvider.System);
        var created = DateTimeOffset.UtcNow.AddMinutes(-minutesAgo);
        await fixture.Store.SaveAsync(new RunRecord(
            runId.Value, status, subject, RunFixture.Request.Appointment, "de", created, created.AddMinutes(1),
            new BudgetUsage(3, 100, 10, 0.1m, false), 0, [], null, Owner: owner), Token);
        if (status == RunStatus.Approved)
        {
            await File.WriteAllTextAsync(Path.Combine(fixture.Store.RunDirectory(runId), RunOutput.BriefingFile), $"# {subject}\n", Token);
        }

        return runId;
    }

    /// <summary>Two briefings of Andrea, two of Beat and one without owner (from the terminal).</summary>
    private async Task<(RunId AndreaWaiting, RunId AndreaDone, RunId BeatWaiting, RunId BeatDone, RunId Ownerless)> BriefingsAsync()
    {
        andrea = await AccountTestClient.CreateAccountAsync(web, Andrea);
        beat = await AccountTestClient.CreateAccountAsync(web, Beat);
        await AccountTestClient.CreateAccountAsync(web, Admin, admin: true);
        return (
            await SaveAsync("Andreas Thema", RunStatus.AwaitingApproval, andrea.Id, 5),
            await SaveAsync("Andreas Ergebnis", RunStatus.Approved, andrea.Id, 4),
            await SaveAsync("Beats Thema", RunStatus.AwaitingApproval, beat.Id, 3),
            await SaveAsync("Beats Ergebnis", RunStatus.Approved, beat.Id, 2),
            await SaveAsync("Ohne Besitzer", RunStatus.AwaitingApproval, null, 1));
    }

    private async Task<AccountTestClient> SignedInAsync(string email)
    {
        var client = new AccountTestClient(web);
        await client.SignedInAsync(email);
        return client;
    }

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(AccountTestClient client, string path)
    {
        using var response = await client.Http.GetAsync(path, Token);
        return (response.StatusCode, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Token)));
    }

    [Fact]
    public async Task The_lists_show_only_the_own_briefings()
    {
        await BriefingsAsync();
        var client = await SignedInAsync(Andrea);

        var overview = await client.PageAsync("/runs");
        var start = await client.PageAsync("/");

        foreach (var page in new[] { overview, start })
        {
            Assert.Contains("Andreas Thema", page, StringComparison.Ordinal);
            Assert.DoesNotContain("Beats", page, StringComparison.Ordinal);
            Assert.DoesNotContain("Ohne Besitzer", page, StringComparison.Ordinal);
        }

        Assert.Contains("Andreas Ergebnis", overview, StringComparison.Ordinal);
        Assert.Matches("data-testid=\"wartende\">1<", overview);
    }

    [Fact]
    public async Task A_foreign_briefing_answers_like_an_unknown_one_also_for_administrators()
    {
        var (andreaWaiting, _, beatWaiting, _, ownerless) = await BriefingsAsync();
        var client = await SignedInAsync(Andrea);
        var unknown = RunId.New(TimeProvider.System);

        var own = await GetAsync(client, $"/runs/{andreaWaiting}");
        Assert.Equal(HttpStatusCode.OK, own.Status);
        Assert.Contains("Andreas Thema", own.Body, StringComparison.Ordinal);

        foreach (var runId in new[] { beatWaiting, ownerless, unknown })
        {
            var (status, body) = await GetAsync(client, $"/runs/{runId}");
            Assert.Equal(HttpStatusCode.NotFound, status);
            Assert.Contains("Briefing nicht gefunden", body, StringComparison.Ordinal);
            Assert.DoesNotContain("Beats", body, StringComparison.Ordinal);
            Assert.DoesNotContain("Ohne Besitzer", body, StringComparison.Ordinal);
        }

        var admin = await SignedInAsync(Admin);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(admin, $"/runs/{andreaWaiting}")).Status);
        Assert.DoesNotContain("Andreas", await admin.PageAsync("/runs"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_files_of_own_briefings_can_be_downloaded()
    {
        var (_, andreaDone, _, beatDone, _) = await BriefingsAsync();
        var client = await SignedInAsync(Andrea);

        var own = await GetAsync(client, "/" + RunFiles.Url(andreaDone, RunOutput.BriefingFile));
        var foreign = await GetAsync(client, "/" + RunFiles.Url(beatDone, RunOutput.BriefingFile));
        var admin = await GetAsync(await SignedInAsync(Admin), "/" + RunFiles.Url(andreaDone, RunOutput.BriefingFile));

        Assert.Equal(HttpStatusCode.OK, own.Status);
        Assert.Contains("Andreas Ergebnis", own.Body, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status);
        Assert.Equal(HttpStatusCode.NotFound, admin.Status);
    }

    [Fact]
    public async Task A_foreign_briefing_cannot_be_decided()
    {
        var (andreaWaiting, _, _, _, _) = await BriefingsAsync();
        var coordinator = web.Services.GetRequiredService<RunCoordinator>();

        var result = await coordinator.DecideAsync(andreaWaiting, ApprovalDecision.Approve(), RunScope.Of(beat.Id), Token);

        Assert.Equal(DecideOutcome.NotWaiting, result.Outcome);
        Assert.Equal(RunStatus.AwaitingApproval, (await fixture.Store.LoadAsync(andreaWaiting, Token))!.Status);
    }

    [Fact]
    public void The_scope_lets_everyone_see_all_without_accounts_and_only_the_own_with()
    {
        var local = WebSettings.Load(TestConfiguration.From(fixture.Variables((WebAuth.Variable, "local"))), inContainer: false);
        var accounts = WebSettings.Load(TestConfiguration.From(fixture.Variables((WebAuth.Variable, "accounts"))), inContainer: false);
        var person = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "a1")], "Test"));

        Assert.True(RunScope.For(local, null).Allows(null));
        Assert.True(RunScope.For(local, person).Allows("b2"));
        var own = RunScope.For(accounts, person);
        Assert.True(own.Allows("a1"));
        Assert.False(own.Allows("b2"));
        Assert.False(own.Allows(null));
        Assert.False(RunScope.For(accounts, null).Allows(null));
        Assert.False(RunScope.For(accounts, new System.Security.Claims.ClaimsPrincipal()).Allows("a1"));
    }
}
