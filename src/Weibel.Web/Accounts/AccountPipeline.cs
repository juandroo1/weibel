using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Antiforgery;

namespace Weibel.Web.Accounts;

/// <summary>Parts of the request pipeline of the mode accounts: rate limit, «Passwort festlegen» first, sign-out.</summary>
public static class AccountPipeline
{
    public const string SetupPath = "/einrichtung";

    public const string PasswordPath = "/konto/passwort";

    public const string SignOutPath = "/konto/abmelden";

    public const string AccountPath = "/konto";

    public const string CodePath = "/konto/anmelden/code";

    public const string TwoFactorPath = "/konto/zwei-faktor";

    /// <summary>Attempts per minute and address on sign-in and setup (plan.md, section 3).</summary>
    public const int AttemptsPerMinute = 10;

    public const string TooManyAttempts = "Zu viele Versuche. Bitte in einer Minute erneut versuchen.";

    /// <summary>Paths that stay reachable while the password must be set first: that page, sign-out, health, scripts.</summary>
    private static readonly string[] BeforePassword = [PasswordPath, SignOutPath, "/health", "/_framework"];

    public static IServiceCollection AddAccountRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => IsLimited(context.Request)
                ? RateLimitPartition.GetFixedWindowLimiter(
                    "adresse:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unbekannt"),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                : RateLimitPartition.GetNoLimiter("frei"));
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await context.HttpContext.Response.WriteAsync(TooManyAttempts, cancellationToken);
            };
        });

    public static bool IsLimited(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return HttpMethods.IsPost(request.Method)
            && (request.Path.Equals(AccountStore.SignInPath, StringComparison.OrdinalIgnoreCase)
                || request.Path.Equals(CodePath, StringComparison.OrdinalIgnoreCase)
                || request.Path.Equals(SetupPath, StringComparison.OrdinalIgnoreCase)
                // Guessing the current password or a code with a session taken over (spec 004, task 2.1).
                || request.Path.Equals(PasswordPath, StringComparison.OrdinalIgnoreCase)
                || request.Path.Equals(TwoFactorPath, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>After a one-time password every page leads to «Passwort festlegen» (AK-2.4).</summary>
    public static IApplicationBuilder UsePasswordFirst(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.User.HasClaim(claim => claim.Type == AccountClaims.MustChangePassword)
                && !IsReachableBeforePassword(context.Request.Path))
            {
                context.Response.Redirect(PasswordPath);
                return;
            }

            await next(context);
        });

    /// <summary>Styles, fonts and scripts too (a file name with an extension), but not the downloads of briefings.</summary>
    public static bool IsReachableBeforePassword(PathString path) =>
        BeforePassword.Any(allowed => path.StartsWithSegments(allowed, StringComparison.OrdinalIgnoreCase))
        || (System.IO.Path.HasExtension(path.Value) && !path.StartsWithSegments("/runs", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Sign-out as a POST with an antiforgery token (AK-1.3); afterwards the sign-in. Without a valid token: 400,
    /// so that no other site can sign a person out.
    /// </summary>
    public static IEndpointConventionBuilder MapSignOut(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost(SignOutPath, async (HttpContext context, IAntiforgery antiforgery, AccountService accounts) =>
        {
            if (!await antiforgery.IsRequestValidAsync(context))
            {
                return Results.BadRequest();
            }

            await accounts.SignOutAsync(context.User);
            return Results.LocalRedirect(AccountStore.SignInPath);
        }).DisableAntiforgery();
}
