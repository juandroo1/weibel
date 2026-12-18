using System.Globalization;
using System.Security.Claims;

using Microsoft.AspNetCore.Identity;

using Weibel.Web.Hosting;

namespace Weibel.Web.Accounts;

/// <summary>Model and cost limit of a person (AK-4.1, AK-4.6); <paramref name="OwnCost"/> false while the server's limit applies.</summary>
public sealed record ModelSettings(string Model, decimal MaxCostUsd, bool OwnCost);

public sealed record SettingsResult(bool Succeeded, string? ModelError = null, string? CostError = null);

/// <summary>
/// The model and the cost limit per briefing in the account (spec 004, US-4). Without an own value the cost limit
/// of the server applies (<c>WEIBEL_BUDGET_MAX_COST_USD</c>), at most the upper bound of the web UI. A singleton with
/// one scope per action, as the account page is interactive.
/// </summary>
public sealed class AccountSettings(IServiceScopeFactory scopes, WebSettings settings)
{
    /// <summary>Upper bound of the cost limit (<c>WEIBEL_WEB_MAX_COST_USD_LIMIT</c>).</summary>
    public decimal Limit => settings.Web.MaxCostUsdLimit;

    /// <summary>The cost limit of the server, at most the upper bound.</summary>
    public decimal ServerCostUsd => Math.Min(settings.Weibel.Budget.MaxCostUsd, Limit);

    /// <summary>Whether Opus 5.5 can be chosen at all on this server.</summary>
    public bool OpusPossible => Limit >= WeibelModels.OpusMinimumCostUsd;

    public async Task<ModelSettings> GetAsync(ClaimsPrincipal principal)
    {
        await using var scope = scopes.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>().GetUserAsync(principal)
            ?? throw new InvalidOperationException("Kein Konto.");
        return Of(user);
    }

    public ModelSettings Of(WeibelUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return new(WeibelModels.Normalize(user.Model), user.MaxCostUsd is { } own ? Math.Min(own, Limit) : ServerCostUsd, user.MaxCostUsd is not null);
    }

    /// <summary>Saves only a valid combination (AK-4.6): within the bounds, with Opus at least 3 USD.</summary>
    public async Task<SettingsResult> SaveAsync(ClaimsPrincipal principal, string model, decimal maxCostUsd)
    {
        var result = Check(model, maxCostUsd);
        if (!result.Succeeded)
        {
            return result;
        }

        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>();
        var user = await users.GetUserAsync(principal) ?? throw new InvalidOperationException("Kein Konto.");
        user.Model = model;
        user.MaxCostUsd = decimal.Round(maxCostUsd, 2);
        await users.UpdateAsync(user);
        AccountTelemetry.Record(AccountTelemetry.SettingsChanged, user.Id, model: model);
        return result;
    }

    /// <summary>The messages for a model and a cost limit, also for the start of a briefing.</summary>
    public SettingsResult Check(string? model, decimal maxCostUsd)
    {
        if (model is null || !WeibelModels.Selectable.Contains(model))
        {
            return new(false, ModelError: "Bitte ein Modell wählen.");
        }

        if (model == WeibelModels.Opus && !OpusPossible)
        {
            return new(false, ModelError: $"Opus 5.5 ist hier nicht wählbar: Es braucht ein Kostenlimit von mindestens {Usd(WeibelModels.OpusMinimumCostUsd)} USD, die Obergrenze liegt bei {Usd(Limit)} USD.");
        }

        if (maxCostUsd < WeibelModels.LowestCostUsd || maxCostUsd > Limit)
        {
            return new(false, CostError: $"Das Kostenlimit liegt zwischen {Usd(WeibelModels.LowestCostUsd)} und {Usd(Limit)} USD.");
        }

        if (maxCostUsd < WeibelModels.MinimumCostUsd(model))
        {
            return new(false, CostError: OpusNeedsMore);
        }

        return new(true);
    }

    public static readonly string OpusNeedsMore = $"Mit Opus 5.5 beträgt das Kostenlimit mindestens {Usd(WeibelModels.OpusMinimumCostUsd)} USD.";

    public static string Usd(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
