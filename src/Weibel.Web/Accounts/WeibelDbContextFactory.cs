using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Weibel.Web.Accounts;

/// <summary>For <c>dotnet ef migrations add</c> only: the model without starting the web UI.</summary>
internal sealed class WeibelDbContextFactory : IDesignTimeDbContextFactory<WeibelDbContext>
{
    public WeibelDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<WeibelDbContext>().UseSqlite($"Data Source={WeibelDbContext.FileName}").Options);
}
