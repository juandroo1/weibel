using System.Security.Claims;
using System.Security.Cryptography;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

using Weibel.Core.Configuration;
using Weibel.Core.Llm;
using Weibel.Web.Hosting;

namespace Weibel.Web.Accounts;

public enum PersonalRunState
{
    Ready,

    /// <summary>No key in the account (AK-5.2).</summary>
    NoKey,

    /// <summary>The key ring is lost: the key must be stored again.</summary>
    KeyUnreadable,

    /// <summary>Opus 5.5 with a cost limit below 3 USD (AK-4.6).</summary>
    CostTooLow,

    /// <summary>Locked by an administrator, or the account is gone.</summary>
    NoAccount,
}

/// <summary>
/// What a briefing of one person runs with (spec 004, AK-5.1): their key, their model for every role and their cost
/// limit. The key stays in memory for the run only and is never written.
/// </summary>
public sealed record PersonalRun(PersonalRunState State, string? Owner = null, string? Model = null, decimal MaxCostUsd = 0, string? ApiKey = null)
{
    public bool IsReady => State == PersonalRunState.Ready;

    /// <summary>What the person reads, with the next step; null when ready.</summary>
    public string? Message => State switch
    {
        PersonalRunState.NoKey => PersonalRuns.NoKeyMessage,
        PersonalRunState.KeyUnreadable => PersonalRuns.KeyUnreadableMessage,
        PersonalRunState.CostTooLow => PersonalRuns.CostTooLowMessage,
        PersonalRunState.NoAccount => PersonalRuns.NoAccountMessage,
        _ => null,
    };

    /// <summary>Never the key, also not in a debugger or a log of the record.</summary>
    public override string ToString() => $"PersonalRun {{ State = {State}, Owner = {Owner}, Model = {Model}, MaxCostUsd = {MaxCostUsd} }}";
}

/// <summary>Readiness of the language model for one person, without the key (AK-5.2).</summary>
public sealed record PersonalReadiness(bool HasKey, bool Unreadable, ModelSettings Settings);

/// <summary>
/// Briefings with the own key (spec 004, plan.md, section 5): reads key, model and cost limit of a person and derives
/// the configuration of their run from the server's: backend api with their key, their model for every role and
/// their cost limit. Workflow, agents and budget stay as they are. Only in the mode <c>accounts</c>.
/// </summary>
public sealed class PersonalRuns(IServiceScopeFactory scopes, IDataProtectionProvider protection, AccountSettings settings, WebSettings web)
{
    public const string NoKeyMessage = "Kein API-Schlüssel hinterlegt. Hinterlege ihn unter «Konto», dann kannst du Briefings erstellen.";
    public const string KeyUnreadableMessage = "Dein API-Schlüssel lässt sich nicht mehr lesen. Hinterlege ihn unter «Konto» neu.";
    public const string NoAccountMessage = "Dein Konto ist gesperrt.";

    public static readonly string CostTooLowMessage =
        $"Opus 5.5 braucht ein Kostenlimit von mindestens {AccountSettings.Usd(WeibelModels.OpusMinimumCostUsd)} USD. Ändere es unter «Konto».";

    private readonly IDataProtector protector = protection.CreateProtector(ApiKeyStore.Purpose);

    /// <summary>Key and settings for the form, without reading the key.</summary>
    public async Task<PersonalReadiness?> ReadinessAsync(ClaimsPrincipal person)
    {
        ArgumentNullException.ThrowIfNull(person);
        await using var scope = scopes.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>().GetUserAsync(person);
        if (user is null)
        {
            return null;
        }

        return new(user.ApiKeyProtected is not null, user.ApiKeyProtected is not null && Reveal(user.ApiKeyProtected) is null, settings.Of(user));
    }

    /// <summary>A new briefing of the signed-in person with the model of the form (null: the model of the account).</summary>
    public async Task<PersonalRun> ForStartAsync(ClaimsPrincipal person, string? model)
    {
        ArgumentNullException.ThrowIfNull(person);
        var id = person.FindFirstValue(ClaimTypes.NameIdentifier);
        return id is null ? new(PersonalRunState.NoAccount) : await ForAsync(id, model, checkCost: true);
    }

    /// <summary>
    /// The continuation of a briefing (AK-4.5): the model it started with and the current key of its owner. The cost
    /// limit is the current one of the account; the Opus minimum is not checked again, the briefing has started.
    /// </summary>
    public Task<PersonalRun> ForResumeAsync(string owner, string model) => ForAsync(owner, model, checkCost: false);

    /// <summary>The configuration of the run (AK-5.1): the server's, with backend api, the key, the model and the cost limit of the person.</summary>
    public WeibelConfiguration Configuration(PersonalRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (!run.IsReady)
        {
            throw new InvalidOperationException("Der Lauf ist nicht bereit.");
        }

        var server = web.Weibel;
        var llm = new LlmOptions { Backend = LlmOptions.Api, ApiKey = run.ApiKey, ClaudeExecutable = server.Llm.ClaudeExecutable };
        var models = new ModelOptions
        {
            Research = run.Model!,
            Travel = run.Model!,
            Author = run.Model!,
            Reviewer = run.Model!,
            Single = run.Model!,
            Judge = server.Models.Judge,
        };
        var budget = new BudgetOptions { MaxCostUsd = run.MaxCostUsd, MaxLlmCalls = server.Budget.MaxLlmCalls };
        return server with { Llm = llm, Models = models, Budget = budget };
    }

    private async Task<PersonalRun> ForAsync(string owner, string? model, bool checkCost)
    {
        await using var scope = scopes.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>().FindByIdAsync(owner);
        if (user is null || AccountAdmin.IsLockedByAdministrator(user))
        {
            return new(PersonalRunState.NoAccount);
        }

        if (user.ApiKeyProtected is null)
        {
            return new(PersonalRunState.NoKey, owner);
        }

        if (Reveal(user.ApiKeyProtected) is not { } key)
        {
            return new(PersonalRunState.KeyUnreadable, owner);
        }

        var own = settings.Of(user);
        var chosen = model is null ? own.Model : WeibelModels.Normalize(model);
        if (checkCost && !settings.Check(chosen, own.MaxCostUsd).Succeeded)
        {
            return new(PersonalRunState.CostTooLow, owner, chosen);
        }

        return new(PersonalRunState.Ready, owner, chosen, own.MaxCostUsd, key);
    }

    private string? Reveal(string protectedKey)
    {
        try
        {
            return protector.Unprotect(protectedKey);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
