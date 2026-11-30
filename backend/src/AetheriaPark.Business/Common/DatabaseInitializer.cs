using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AetheriaPark.Business.Common;

public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AetheriaParkDbContext db = scope.ServiceProvider.GetRequiredService<AetheriaParkDbContext>();
        await db.Database.MigrateAsync(cancellationToken);

        BootstrapAdminSeeder seeder = scope.ServiceProvider.GetRequiredService<BootstrapAdminSeeder>();
        await seeder.SeedAsync(cancellationToken);
    }
}
