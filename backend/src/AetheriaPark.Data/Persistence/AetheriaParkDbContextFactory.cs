using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AetheriaPark.Data.Persistence;

public sealed class AetheriaParkDbContextFactory : IDesignTimeDbContextFactory<AetheriaParkDbContext>
{
    public AetheriaParkDbContext CreateDbContext(string[] args)
    {
        string connectionString = Environment.GetEnvironmentVariable("AETHERIAPARK_CONNECTION_STRING")
            ?? throw new InvalidOperationException(
                "Set AETHERIAPARK_CONNECTION_STRING before running EF Core commands.");

        DbContextOptions<AetheriaParkDbContext> options =
            new DbContextOptionsBuilder<AetheriaParkDbContext>()
                .UseNpgsql(connectionString)
                .Options;

        return new AetheriaParkDbContext(options);
    }
}
