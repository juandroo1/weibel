using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using Weibel.Web.Hosting;

namespace Weibel.Web.Accounts;

/// <summary>
/// Data of the mode <c>accounts</c> (spec 004, plan.md, section 3 and 4): identity with EF Core and SQLite, the
/// cookie with the fallback policy «signed in», and the key ring in the data directory.
/// </summary>
public static class AccountStore
{
    /// <summary>Folder of the key ring in the data directory.</summary>
    public const string KeysFolder = "keys";

    /// <summary>Application name of Data Protection; protected data of other names stays unreadable.</summary>
    public const string ApplicationName = "Weibel";

    /// <summary>The sign-in (AK-1.1).</summary>
    public const string SignInPath = "/konto/anmelden";

    /// <summary>Name of the session cookie; without <c>__Host-</c>, which needs HTTPS (decision log, task 0.3).</summary>
    public const string CookieName = "weibel-auth";

    public const int MinPasswordLength = 12;

    public const int MaxFailedAttempts = 5;

    public static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan SessionTime = TimeSpan.FromHours(8);

    public static IServiceCollection AddWeibelAccounts(this IServiceCollection services)
    {
        services.AddDbContext<WeibelDbContext>((provider, options) => options.UseSqlite(
            $"Data Source={Path.Combine(provider.GetRequiredService<WebSettings>().Weibel.Data.DataDirectory, WeibelDbContext.FileName)}"));
        services.AddIdentityCore<WeibelUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // At least 12 characters, no character classes (NIST SP 800-63B; AK-1.5).
                options.Password.RequiredLength = MinPasswordLength;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                // Five failed attempts lock the account for 15 minutes (AK-1.2).
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = MaxFailedAttempts;
                options.Lockout.DefaultLockoutTimeSpan = LockoutTime;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<WeibelDbContext>()
            .AddUserStore<ProtectedUserStore>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<GermanIdentityErrors>()
            .AddClaimsPrincipalFactory<AccountClaims>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = SignInPath;
            options.AccessDeniedPath = SignInPath;
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = SessionTime;
            options.SlidingExpiration = true;
        });

        // The security stamp on every page request (plan.md, section 3): sign-out, lockout and a new password end
        // every other session at once.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddCascadingAuthenticationState();
        services.AddScoped<AuthenticationStateProvider, RevalidatingAccountState>();
        services.AddScoped<AccountService>();
        services.AddSingleton<AccountAdmin>();
        services.AddHttpClient(ApiKeyCheck.ClientName);
        services.AddSingleton<IApiKeyCheck, ApiKeyCheck>();
        services.AddSingleton<ApiKeyStore>();
        services.AddSingleton<AccountSettings>();
        services.AddSingleton<PersonalRuns>();
        services.AddSingleton<SetupCode>();
        services.AddAccountRateLimit();
        return services;
    }

    /// <summary>
    /// Keys of Data Protection in <c>keys/</c> of the data directory, read from the final configuration; on Windows
    /// also protected with DPAPI. In the mode <c>accounts</c> and in a container.
    /// </summary>
    public static IServiceCollection AddWeibelKeyRing(this IServiceCollection services)
    {
        var builder = services.AddDataProtection().SetApplicationName(ApplicationName);
        if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi();
        }

        services.AddOptions<KeyManagementOptions>().Configure<WebSettings, ILoggerFactory>((options, settings, loggers) =>
            options.XmlRepository = new FileSystemXmlRepository(KeyRing(settings), loggers));
        return services;
    }

    public static DirectoryInfo KeyRing(WebSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new DirectoryInfo(Path.Combine(settings.Weibel.Data.DataDirectory, KeysFolder));
    }

    /// <summary>
    /// At start: data directory, migrations, both roles (plan.md, section 3); without an account also the code of the
    /// first setup, in the log (decision log, task 0.3).
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        Directory.CreateDirectory(services.GetRequiredService<WebSettings>().Weibel.Data.DataDirectory);
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WeibelDbContext>().Database.MigrateAsync(cancellationToken);
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in WeibelRoles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                var result = await roles.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Rolle {role} nicht angelegt: {string.Join("; ", result.Errors.Select(error => error.Description))}");
                }
            }
        }

        if (!await scope.ServiceProvider.GetRequiredService<UserManager<WeibelUser>>().Users.AnyAsync(cancellationToken))
        {
            var code = services.GetRequiredService<SetupCode>().Create();
            services.GetRequiredService<ILoggerFactory>().CreateLogger("Weibel.Web.Einrichtung").LogWarning(
                "Noch kein Konto. Ersteinrichtung unter {Path} mit dem Einrichtungscode {Code}; er gilt, bis das erste Konto angelegt ist.",
                AccountPipeline.SetupPath,
                code);
        }
    }
}
