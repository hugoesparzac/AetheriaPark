using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AetheriaPark.IntegrationTests.Features.Users;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task Database_EnforcesCaseInsensitiveUsername_AmongNonDeletedAccounts()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Employee firstEmployee = CreateEmployee("DOC-CASE-1", "case1@example.com");
        Employee secondEmployee = CreateEmployee("DOC-CASE-2", "case2@example.com");
        _ = db.Employees.Add(firstEmployee);
        _ = db.Employees.Add(secondEmployee);
        _ = db.Users.Add(CreateUser(firstEmployee.Id, "Case.User"));
        _ = await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        _ = db.Users.Add(CreateUser(secondEmployee.Id, "case.user"));

        // Act
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(act);
        var postgresException = exception.InnerException as PostgresException;
        Assert.NotNull(postgresException);
        Assert.Equal("ux_users_username_active", postgresException.ConstraintName);
    }

    [Fact]
    public async Task Database_EnforcesSingleActiveAccountPerEmployee()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Employee employee = CreateEmployee("DOC-EMP-1", "employee1@example.com");
        _ = db.Employees.Add(employee);
        _ = db.Users.Add(CreateUser(employee.Id, "first.user"));
        _ = await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        _ = db.Users.Add(CreateUser(employee.Id, "second.user"));

        // Act
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(act);
        var postgresException = exception.InnerException as PostgresException;
        Assert.NotNull(postgresException);
        Assert.Equal("ux_users_employee_id_active", postgresException.ConstraintName);
    }

    [Fact]
    public async Task Database_AllowsUsernameAndEmployeeReuseAfterSoftDelete()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Employee employee = CreateEmployee("DOC-REUSE-1", "reuse@example.com");
        User firstUser = CreateUser(employee.Id, "reuse.case");
        _ = db.Employees.Add(employee);
        _ = db.Users.Add(firstUser);
        _ = await db.SaveChangesAsync();
        firstUser.DeletedAt = DateTimeOffset.UtcNow;
        _ = await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        User replacement = CreateUser(employee.Id, "REUSE.CASE");
        _ = db.Users.Add(replacement);

        // Act
        _ = await db.SaveChangesAsync();

        // Assert
        int activeCount = await db.Users.CountAsync(user => user.EmployeeId == employee.Id);
        int totalCount = await db.Users
            .IgnoreQueryFilters()
            .CountAsync(user => user.EmployeeId == employee.Id);
        Assert.Equal(1, activeCount);
        Assert.Equal(2, totalCount);
    }

    [Fact]
    public async Task Repository_MapsDuplicateActiveUsername_ToUniqueViolation()
    {
        // Arrange
        Employee firstEmployee = CreateEmployee("DOC-REPO-1", "repo1@example.com");
        Employee secondEmployee = CreateEmployee("DOC-REPO-2", "repo2@example.com");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Employees.Add(firstEmployee);
            _ = seed.Employees.Add(secondEmployee);
            _ = seed.Users.Add(CreateUser(firstEmployee.Id, "Case.User"));
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        UserRepository repository = new(db);
        await repository.AddAsync(
            CreateUser(secondEmployee.Id, "case.user"),
            CancellationToken.None);

        // Act
        Func<Task> act = () => repository.SaveChangesAsync(CancellationToken.None);

        // Assert
        UserUsernameUniqueViolationException exception =
            await Assert.ThrowsAsync<UserUsernameUniqueViolationException>(act);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public async Task Repository_MapsDuplicateEmployeeAccount_ToUniqueViolation()
    {
        // Arrange
        Employee employee = CreateEmployee("DOC-REPO-3", "repo3@example.com");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Employees.Add(employee);
            _ = seed.Users.Add(CreateUser(employee.Id, "first.repo"));
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        UserRepository repository = new(db);
        await repository.AddAsync(
            CreateUser(employee.Id, "second.repo"),
            CancellationToken.None);

        // Act
        Func<Task> act = () => repository.SaveChangesAsync(CancellationToken.None);

        // Assert
        UserEmployeeUniqueViolationException exception =
            await Assert.ThrowsAsync<UserEmployeeUniqueViolationException>(act);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public async Task Repository_MapsConcurrentUpdate_ToUpdateConflict()
    {
        // Arrange
        Employee employee = CreateEmployee("DOC-REPO-4", "repo4@example.com");
        User user = CreateUser(employee.Id, "concurrent.user");
        Guid userId = user.Id;
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Employees.Add(employee);
            _ = seed.Users.Add(user);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext firstDb = new(_options);
        await using AetheriaParkDbContext secondDb = new(_options);
        UserRepository firstRepository = new(firstDb);
        UserRepository secondRepository = new(secondDb);
        User? firstCopy = await firstRepository.FindByIdWithEmployeeAsync(
            userId,
            CancellationToken.None);
        User? secondCopy = await secondRepository.FindByIdWithEmployeeAsync(
            userId,
            CancellationToken.None);
        Assert.NotNull(firstCopy);
        Assert.NotNull(secondCopy);
        firstCopy.Username = "concurrent.first";
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        secondCopy.Username = "concurrent.second";

        // Act
        Func<Task> act = () => secondRepository.SaveChangesAsync(CancellationToken.None);

        // Assert
        UserUpdateConflictException exception =
            await Assert.ThrowsAsync<UserUpdateConflictException>(act);
        Assert.NotNull(exception.InnerException);
    }

    private static Employee CreateEmployee(string documentNumber, string email) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = documentNumber,
            Email = email,
            Role = EmployeeRole.RideOperator,
        };

    private static User CreateUser(Guid employeeId, string username) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            Username = username,
            PasswordHash = "hash",
            IsActive = true,
        };
}
