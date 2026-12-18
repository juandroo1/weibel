using Microsoft.AspNetCore.Authorization;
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

    /// <summary>Placeholder until task 0.3, then the sign-in (AK-1.1).</summary>
    public const string SignInPath = "/konto/anmelden";

    public static IServiceCollection AddWeibelAccounts(this IServiceCollection services)
    {
        services.AddDbContext<WeibelDbContext>((provider, options) => options.UseSqlite(
            $"Data Source={Path.Combine(provider.GetRequiredService<WebSettings>().Weibel.Data.DataDirectory, WeibelDbContext.FileName)}"));
        services.AddIdentityCore<WeibelUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<WeibelDbContext>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(options => options.LoginPath = SignInPath);
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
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

    /// <summary>At start: data directory, migrations, both roles (plan.md, section 3).</summary>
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
    }
}
