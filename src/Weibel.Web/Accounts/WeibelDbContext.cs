using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Weibel.Web.Accounts;

/// <summary>Accounts and roles in SQLite, file <see cref="FileName"/> in the data directory (plan.md, section 3).</summary>
public sealed class WeibelDbContext(DbContextOptions<WeibelDbContext> options) : IdentityDbContext<WeibelUser>(options)
{
    public const string FileName = "weibel.db";

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        builder.Entity<WeibelUser>(user =>
        {
            user.Property(u => u.ApiKeyHint).HasMaxLength(4);
            user.Property(u => u.Model).HasMaxLength(64).HasDefaultValue(WeibelUser.DefaultModel);
        });
    }
}
