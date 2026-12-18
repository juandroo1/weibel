using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Anthropic;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Weibel.Core.Llm;
using Weibel.Core.Requests;
using Weibel.Core.Telemetry;
using Weibel.Tests.Shared;
using Weibel.Web.Accounts;
using Weibel.Web.Health;
using Weibel.Web.Hosting;
using Weibel.Web.Runs;
using Weibel.Workflow.Output;
using Weibel.Workflow.Runs;

namespace Weibel.Web.Tests;

/// <summary>
/// Briefings with the own key and model (spec 004, task 1.3; AK-2.3, AK-4.4, AK-4.5, AK-5.1 to AK-5.4) with fake
/// models, the mocks and a test key, without cost and without network.
/// </summary>
public sealed class PersonalRunTests : IAsyncDisposable
{
    private const string Key = "sk-ant-api03-PersonalTestKey0123456789abcdefWXYZ";
    private const string OtherKey = "sk-ant-api03-OtherPersonKey0123456789abcdefABCD";

    private readonly RunFixture fixture = new();
    private readonly GateChatClient gate = new(RunFixture.Author());
    private WebFactory? web;
    private RunCoordinator? coordinator;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        gate.Open();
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

    /// <summary>
    /// A coordinator with accounts and a fixed clock, beside the web UI that holds the accounts. The server's language
    /// model is not ready: with accounts only the key of the person counts (AK-5.1).
    /// </summary>
    private RunCoordinator Start(AgentBackends? backends = null, params (string Name, string? Value)[] more)
    {
        (string, string?)[] variables = [(WebAuth.Variable, "accounts"), .. more];
        web = new WebFactory(fixture, variables);
        var clock = new FixedTimeProvider(RunFixture.Now);
        var launcher = new RunLauncher(fixture.Configuration(variables), clock, backends ?? RunFixture.Backends(), fixture.Http, RunSurface.Web);
        var settings = WebSettings.Load(TestConfiguration.From(fixture.Variables(variables)), inContainer: false);
        coordinator = new RunCoordinator(
            launcher, settings, new LlmStatus(FakeModelReadiness.MissingInContainer(), clock), clock, NullLogger<RunCoordinator>.Instance,
            web.Services.GetRequiredService<PersonalRuns>());
        return coordinator;
    }

    private async Task<(WeibelUser User, ClaimsPrincipal Principal)> PersonAsync(string email, string? key = Key, string? model = null, decimal cost = 1.50m)
    {
        var user = await AccountTestClient.CreateAccountAsync(web!, email);
        var principal = await AccountAdminTests.PrincipalAsync(web!, user);
        if (key is not null)
        {
            await StoreKeyAsync(user.Id, key);
        }

        if (model is not null)
        {
            Assert.True((await web!.Services.GetRequiredService<AccountSettings>().SaveAsync(principal, model, cost)).Succeeded);
        }

        return (user, principal);
    }

    private Task StoreKeyAsync(string userId, string? key) => AccountTestClient.WithUsersAsync(web!, async users =>
    {
        var user = (await users.FindByIdAsync(userId))!;
        user.ApiKeyProtected = key is null ? null : web!.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(ApiKeyStore.Purpose).Protect(key);
        user.ApiKeyHint = key?[^4..];
        return await users.UpdateAsync(user);
    });

    private async Task<RunRecord> RecordAsync(RunId runId) => (await fixture.Store.LoadAsync(runId, Token))!;

    private static IEnumerable<Activity> InTrace(ActivityRecorder recorder, string traceId) =>
        recorder.Completed.Where(span => span.TraceId.ToString() == traceId);

    [Fact]
    public async Task Without_a_key_nothing_starts_and_the_message_points_to_the_account()
    {
        var runs = Start();
        var (_, andrea) = await PersonAsync("andrea@example.ch", key: null);

        var result = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);

        Assert.Equal(StartOutcome.NoModel, result.Outcome);
        Assert.Equal(PersonalRuns.NoKeyMessage, result.Message);
        Assert.Contains("«Konto»", result.Message, StringComparison.Ordinal);
        Assert.Empty(runs.ActiveRuns);
        Assert.False(Directory.Exists(fixture.Store.RunsDirectory) && Directory.EnumerateDirectories(fixture.Store.RunsDirectory).Any());
        Assert.Equal(StartOutcome.NoModel, (await runs.StartAsync(RunCoordinatorTests.Input, null, null, Token)).Outcome);
    }

    [Fact]
    public async Task Opus_below_3_usd_in_the_account_starts_nothing()
    {
        var runs = Start();
        var (_, andrea) = await PersonAsync("andrea@example.ch");

        var result = await runs.StartAsync(RunCoordinatorTests.Input, andrea, WeibelModels.Opus, Token);

        Assert.Equal(StartOutcome.NoModel, result.Outcome);
        Assert.Equal(PersonalRuns.CostTooLowMessage, result.Message);
    }

    [Fact]
    public async Task The_configuration_of_a_run_has_the_key_the_model_for_every_role_and_the_cost_limit_of_the_person()
    {
        Start();
        var (_, andrea) = await PersonAsync("andrea@example.ch", model: WeibelModels.Opus, cost: 3.20m);
        var personal = web!.Services.GetRequiredService<PersonalRuns>();

        var run = await personal.ForStartAsync(andrea, null);
        var configuration = personal.Configuration(run);

        Assert.True(run.IsReady);
        Assert.DoesNotContain(Key, run.ToString(), StringComparison.Ordinal);
        Assert.Equal(LlmBackend.Api, configuration.Llm.Kind);
        Assert.Equal(Key, configuration.Llm.ApiKey);
        Assert.All(
            new[] { configuration.Models.Research, configuration.Models.Travel, configuration.Models.Author, configuration.Models.Reviewer, configuration.Models.Single },
            model => Assert.Equal(WeibelModels.Opus, model));
        Assert.Equal(3.20m, configuration.Budget.MaxCostUsd);
        var server = web.Services.GetRequiredService<WebSettings>().Weibel;
        Assert.Equal(server.Budget.MaxLlmCalls, configuration.Budget.MaxLlmCalls);
        Assert.Equal(LlmBackend.ClaudeCode, server.Llm.Kind);
        Assert.Null(server.Llm.ApiKey);
    }

    [Fact]
    public async Task A_briefing_runs_with_the_model_of_the_person_and_never_writes_the_key()
    {
        using var recorder = new ActivityRecorder();
        var runs = Start();
        var (user, andrea) = await PersonAsync("andrea@example.ch", model: WeibelModels.Haiku, cost: 1.00m);

        var start = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        Assert.Equal(StartOutcome.Started, start.Outcome);
        Assert.Equal(RunStatus.AwaitingApproval, (await RunCoordinatorTests.EndOf(runs, start.RunId!)).Result!.Status);

        var record = await RecordAsync(start.RunId!);
        Assert.Equal(user.Id, record.Owner);
        Assert.Equal(WeibelModels.Haiku, record.Model);
        var trace = InTrace(recorder, record.TraceIds[0]).ToList();
        Assert.Equal(WeibelModels.Haiku, trace.Single(span => span.OperationName == RunCoordinator.StartSpan).GetTagItem("weibel.model"));
        var calls = trace.Where(span => span.Source.Name == WeibelTelemetry.LlmSourceName).ToList();
        Assert.NotEmpty(calls);
        Assert.All(calls, call => Assert.Equal(WeibelModels.Haiku, call.GetTagItem("gen_ai.request.model")));

        Assert.Equal(DecideOutcome.Started, (await runs.DecideAsync(start.RunId!, ApprovalDecision.Approve(), Token)).Outcome);
        Assert.Equal(RunStatus.Approved, (await RunCoordinatorTests.EndOf(runs, start.RunId!)).Result!.Status);
        using var report = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(start.RunId!), RunOutput.ReportFile), Token));
        var models = report.RootElement.GetProperty("models").EnumerateObject().Where(model => model.Name is "research" or "travel" or "author" or "reviewer").ToList();
        Assert.Equal(4, models.Count);
        Assert.All(models, model => Assert.Equal(WeibelModels.Haiku, model.Value.GetString()));

        // The key only in memory (AK-3.5, plan.md, section 9): in no file of the data directory, in no span.
        var bytes = Encoding.UTF8.GetBytes(Key);
        foreach (var file in fixture.Data.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            // The database is open: read it beside SQLite.
            await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var content = new MemoryStream();
            await stream.CopyToAsync(content, Token);
            Assert.False(content.ToArray().AsSpan().IndexOf(bytes) >= 0, file.FullName);
        }

        Assert.DoesNotContain(recorder.Completed.SelectMany(span => span.TagObjects), tag => tag.Value?.ToString()?.Contains(Key, StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task A_briefing_continues_with_its_model_even_when_the_account_changed()
    {
        using var recorder = new ActivityRecorder();
        var runs = Start();
        var (_, andrea) = await PersonAsync("andrea@example.ch", model: WeibelModels.Haiku, cost: 1.00m);
        var start = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        await RunCoordinatorTests.EndOf(runs, start.RunId!);
        Assert.True((await web!.Services.GetRequiredService<AccountSettings>().SaveAsync(andrea, WeibelModels.Opus, 3.00m)).Succeeded);

        Assert.Equal(DecideOutcome.Started, (await runs.DecideAsync(start.RunId!, ApprovalDecision.Reject("Bitte kürzer."), Token)).Outcome);
        Assert.Equal(RunStatus.AwaitingApproval, (await RunCoordinatorTests.EndOf(runs, start.RunId!)).Result!.Status);

        var record = await RecordAsync(start.RunId!);
        Assert.Equal(WeibelModels.Haiku, record.Model);
        var resumed = InTrace(recorder, record.TraceIds[^1]).ToList();
        Assert.Equal(WeibelModels.Haiku, resumed.Single(span => span.OperationName == RunCoordinator.ResumeSpan).GetTagItem("weibel.model"));
        var calls = resumed.Where(span => span.Source.Name == WeibelTelemetry.LlmSourceName).ToList();
        Assert.NotEmpty(calls);
        Assert.All(calls, call => Assert.Equal(WeibelModels.Haiku, call.GetTagItem("gen_ai.request.model")));
    }

    [Fact]
    public async Task Without_the_key_of_the_owner_the_briefing_keeps_waiting()
    {
        var runs = Start();
        var (user, andrea) = await PersonAsync("andrea@example.ch");
        var start = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        await RunCoordinatorTests.EndOf(runs, start.RunId!);
        await StoreKeyAsync(user.Id, null);

        var result = await runs.DecideAsync(start.RunId!, ApprovalDecision.Approve(), Token);

        Assert.Equal(DecideOutcome.NoKey, result.Outcome);
        Assert.Equal(PersonalRuns.NoKeyMessage, result.Message);
        Assert.Equal(RunStatus.AwaitingApproval, (await RecordAsync(start.RunId!)).Status);
    }

    [Fact]
    public async Task A_briefing_without_owner_cannot_be_continued_with_accounts()
    {
        var runs = Start();
        var runId = RunId.New(TimeProvider.System);
        await fixture.Store.SaveAsync(new RunRecord(
            runId.Value, RunStatus.AwaitingApproval, "Ausbau Bahninfrastruktur", RunFixture.Request.Appointment, "de", RunFixture.Now, RunFixture.Now,
            new Weibel.Core.Budget.BudgetUsage(3, 100, 10, 0.1m, true), 0, [], null), Token);

        var result = await runs.DecideAsync(runId, ApprovalDecision.Approve(), Token);

        Assert.Equal(DecideOutcome.NoKey, result.Outcome);
        Assert.Equal(RunCoordinator.NoOwnerMessage, result.Message);
    }

    [Fact]
    public async Task A_person_has_one_briefing_in_work_another_person_starts_alongside()
    {
        var runs = Start(RunCoordinatorTests.Waiting(gate), ("WEIBEL_WEB_MAX_ACTIVE_RUNS", "3"));
        var (_, andrea) = await PersonAsync("andrea@example.ch");
        var (_, beat) = await PersonAsync("beat@example.ch", OtherKey);

        var first = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        var second = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        var other = await runs.StartAsync(RunCoordinatorTests.Input, beat, null, Token);

        Assert.Equal(StartOutcome.Started, first.Outcome);
        Assert.Equal(StartOutcome.BusyOwn, second.Outcome);
        Assert.Equal(first.RunId, second.ActiveRun);
        Assert.Equal(RunCoordinator.BusyOwnMessage, second.Message);
        Assert.Equal(StartOutcome.Started, other.Outcome);
    }

    [Fact]
    public async Task The_limit_of_the_web_ui_still_holds_with_accounts()
    {
        var runs = Start(RunCoordinatorTests.Waiting(gate));
        var (_, andrea) = await PersonAsync("andrea@example.ch");
        var (_, beat) = await PersonAsync("beat@example.ch", OtherKey);

        var first = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        var other = await runs.StartAsync(RunCoordinatorTests.Input, beat, null, Token);

        Assert.Equal(StartOutcome.Started, first.Outcome);
        Assert.Equal(StartOutcome.Busy, other.Outcome);
    }

    [Fact]
    public async Task Locking_an_account_cancels_its_briefings_in_work_and_no_others()
    {
        var runs = Start(RunCoordinatorTests.Waiting(gate), ("WEIBEL_WEB_MAX_ACTIVE_RUNS", "3"));
        var admin = await AccountTestClient.CreateAccountAsync(web!, "admin@example.ch", admin: true);
        var (andreaUser, andrea) = await PersonAsync("andrea@example.ch");
        var (_, beat) = await PersonAsync("beat@example.ch", OtherKey);
        var hers = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        var his = await runs.StartAsync(RunCoordinatorTests.Input, beat, null, Token);
        var administration = new AccountAdmin(web!.Services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, runs);

        Assert.True((await administration.LockAsync(await AccountAdminTests.PrincipalAsync(web, admin), andreaUser.Id)).Succeeded);

        var ended = await RunCoordinatorTests.EndOf(runs, hers.RunId!);
        Assert.Equal(RunStatus.Cancelled, ended.Result!.Status);
        Assert.Equal(RunCoordinator.LockedMessage, ended.Result.Message);
        Assert.Equal(RunCoordinator.LockedMessage, (await RecordAsync(hers.RunId!)).Message);
        // His briefing is not touched (both share the fake models, so it may end on its own; never by the lock).
        Assert.DoesNotContain(hers.RunId!, runs.ActiveRuns);
        Assert.NotEqual(RunCoordinator.LockedMessage, runs.Get(his.RunId!)?.Result?.Message);
        Assert.NotEqual(RunCoordinator.LockedMessage, (await RecordAsync(his.RunId!)).Message);
    }

    [Fact]
    public async Task Deleting_an_account_deletes_its_briefings_also_those_in_work_and_no_others()
    {
        var runs = Start(RunCoordinatorTests.Waiting(gate), ("WEIBEL_WEB_MAX_ACTIVE_RUNS", "3"));
        var admin = await AccountTestClient.CreateAccountAsync(web!, "admin@example.ch", admin: true);
        var (andreaUser, andrea) = await PersonAsync("andrea@example.ch");
        var (_, beat) = await PersonAsync("beat@example.ch", OtherKey);
        var hers = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        var his = await runs.StartAsync(RunCoordinatorTests.Input, beat, null, Token);
        var earlier = RunId.New(TimeProvider.System);
        await fixture.Store.SaveAsync(new RunRecord(
            earlier.Value, RunStatus.Approved, "Ein früheres Briefing", RunFixture.Request.Appointment, "de", RunFixture.Now, RunFixture.Now,
            new Weibel.Core.Budget.BudgetUsage(3, 100, 10, 0.1m, true), 0, [], null, Owner: andreaUser.Id), Token);
        var administration = new AccountAdmin(web!.Services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, runs);

        var result = await administration.DeleteAsync(await AccountAdminTests.PrincipalAsync(web, admin), andreaUser.Id);

        Assert.True(result.Succeeded);
        Assert.Null(result.Note);
        Assert.False(Directory.Exists(fixture.Store.RunDirectory(hers.RunId!)));
        Assert.False(Directory.Exists(fixture.Store.RunDirectory(earlier)));
        Assert.Null(runs.Get(hers.RunId!));
        Assert.DoesNotContain(hers.RunId!, runs.ActiveRuns);
        Assert.True(Directory.Exists(fixture.Store.RunDirectory(his.RunId!)));
        Assert.NotNull(await fixture.Store.LoadAsync(his.RunId!, Token));
    }

    [Fact]
    public async Task A_foreign_briefing_cannot_be_cancelled()
    {
        var runs = Start(RunCoordinatorTests.Waiting(gate));
        var (andreaUser, andrea) = await PersonAsync("andrea@example.ch");
        var (beatUser, _) = await PersonAsync("beat@example.ch", OtherKey);
        var hers = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);

        Assert.False(runs.Cancel(hers.RunId!, RunScope.Of(beatUser.Id)));
        Assert.False(runs.Cancel(hers.RunId!, RunScope.Nobody));
        Assert.Contains(hers.RunId!, runs.ActiveRuns);
        Assert.True(runs.Cancel(hers.RunId!, RunScope.Of(andreaUser.Id)));
        Assert.Equal(RunStatus.Cancelled, (await RunCoordinatorTests.EndOf(runs, hers.RunId!)).Result!.Status);
    }

    [Fact]
    public async Task A_key_refused_by_anthropic_ends_the_briefing_with_the_category_and_without_the_key()
    {
        // A real client of the SDK against an answer 401 that repeats the key, as a careless proxy might.
        var refusing = new AnthropicClient
        {
            ApiKey = Key,
            HttpClient = new HttpClient(new FakeAnthropic((Func<HttpRequestMessage, HttpResponseMessage>)(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { type = "error", error = new { type = "authentication_error", message = $"invalid x-api-key {Key}" } }), Encoding.UTF8, "application/json"),
            }))),
            MaxRetries = 0,
        }.AsIChatClient(WeibelModels.Sonnet, 100);
        var runs = Start(new AgentBackends(refusing, refusing, refusing, refusing, refusing));
        var (_, andrea) = await PersonAsync("andrea@example.ch");

        var start = await runs.StartAsync(RunCoordinatorTests.Input, andrea, null, Token);
        var ended = await RunCoordinatorTests.EndOf(runs, start.RunId!);

        Assert.Equal(RunStatus.Failed, ended.Result!.Status);
        var record = await RecordAsync(start.RunId!);
        Assert.Equal(LlmFailure.InvalidKey, record.LlmFailure);
        Assert.NotNull(record.Message);
        Assert.DoesNotContain(Key, record.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, ended.Result.Message ?? "", StringComparison.Ordinal);
        Assert.DoesNotContain(Key, await File.ReadAllTextAsync(Path.Combine(fixture.Store.RunDirectory(start.RunId!), "run.json"), Token), StringComparison.Ordinal);
    }
}
