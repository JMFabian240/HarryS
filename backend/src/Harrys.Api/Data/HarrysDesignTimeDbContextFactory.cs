using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Harrys.Api.Data;

public sealed class HarrysDesignTimeDbContextFactory : IDesignTimeDbContextFactory<HarrysDbContext>
{
    public HarrysDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("CONNECTION_STRINGS__MIGRATIONS")
            ?? Environment.GetEnvironmentVariable("CONNECTION_STRINGS__DEFAULT")
            ?? "Host=localhost;Port=5432;Database=harrys;Username=harrys_owner";

        var optionsBuilder = new DbContextOptionsBuilder<HarrysDbContext>();
        optionsBuilder.UseNpgsql(connectionString);
        return new HarrysDbContext(optionsBuilder.Options);
    }
}
