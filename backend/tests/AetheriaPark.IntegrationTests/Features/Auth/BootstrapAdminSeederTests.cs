using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AetheriaPark.IntegrationTests.Features.Auth;

[Collection(PostgreSqlCollection.Name)]
public sealed class BootstrapAdminSeederTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly DbContextOptions<AetheriaParkDbContext> _options =
        new DbContextOptionsBuilder<AetheriaParkDbContext>()
            .UseNpgsql(fixture.ConnectionString)
            .Options;

    public async ValueTask InitializeAsync()
    {
        await using AetheriaParkDbContext db = new(_options);
        _ = await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task BootstrapSeeder_CreatesAdminOnce_AcrossRepeatedStartups()
    {
        // Arrange
        BootstrapAdminOptions options = new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "ADMIN-001",
            Email = "admin@aetheria.park",
            Username = "admin",
            Password = "ChangeMe123!",
        };
        await using AetheriaParkDbContext db = new(_options);
        BootstrapAdminSeeder seeder = new(new UserRepository(db), Options.Create(options));

        // Act
        await seeder.SeedAsync(CancellationToken.None);
        await seeder.SeedAsync(CancellationToken.None);

        // Assert
        Assert.Equal(1, await db.Employees.CountAsync());
        Assert.Equal(1, await db.Users.CountAsync());

        User user = await db.Users.Include(candidate => candidate.Employee).SingleAsync();
        Assert.True(user.IsActive);
        Assert.Equal("admin", user.Username);
        Assert.Equal(EmployeeRole.Admin, user.Employee.Role);
        Assert.Equal("Ada", user.Employee.FirstName);
        Assert.Equal("Lovelace", user.Employee.LastName);
        Assert.Equal("ADMIN-001", user.Employee.DocumentNumber);
        Assert.Equal("admin@aetheria.park", user.Employee.Email);
        Assert.NotEqual("ChangeMe123!", user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("ChangeMe123!", user.PasswordHash));
    }
}
