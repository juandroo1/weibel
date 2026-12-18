using System.Security.Claims;

using Microsoft.AspNetCore.Components.Authorization;

using Weibel.Web.Hosting;

namespace Weibel.Web.Runs;

/// <summary>
/// Which briefings a person sees and may act on (spec 004, US-6): without accounts all of them, with accounts only
/// their own (AK-6.2); briefings without owner are then visible to nobody (AK-6.3). The id of the person comes from
/// the sign-in, never from an address or a form (plan.md, section 6).
/// </summary>
public sealed class RunScope
{
    private RunScope(string? owner, bool all)
    {
        Owner = owner;
        All = all;
    }

    /// <summary>Without accounts (mode local): every briefing, as in spec 002 and 003.</summary>
    public static RunScope Everyone { get; } = new(null, all: true);

    /// <summary>With accounts but without a person: nothing.</summary>
    public static RunScope Nobody { get; } = new(null, all: false);

    public static RunScope Of(string owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        return new(owner, all: false);
    }

    public string? Owner { get; }

    public bool All { get; }

    public bool Allows(string? owner) => All || (Owner is not null && owner == Owner);

    /// <summary>The scope of a person: their id with accounts, everything without.</summary>
    public static RunScope For(WebSettings settings, ClaimsPrincipal? person)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Auth != WebAuthMode.Accounts)
        {
            return Everyone;
        }

        return person?.Identity?.IsAuthenticated == true && person.FindFirstValue(ClaimTypes.NameIdentifier) is { Length: > 0 } id ? Of(id) : Nobody;
    }

    /// <summary>The scope of a component: the cascaded authentication state, if there is one.</summary>
    public static async Task<RunScope> ForAsync(WebSettings settings, Task<AuthenticationState>? authentication) =>
        For(settings, authentication is null ? null : (await authentication).User);
}
