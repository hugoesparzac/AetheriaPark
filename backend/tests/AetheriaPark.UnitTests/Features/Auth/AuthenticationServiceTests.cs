using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.UnitTests.Features.Auth;

public sealed class AuthenticationServiceTests
{
    [Fact]
    public async Task AuthenticateAsync_ReturnsProfileAndRole_WhenAdminCredentialsAreValid()
    {
        // Arrange
        Employee employee = new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Role = EmployeeRole.Admin,
        };
        User user = new()
        {
            IsActive = true,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Employee = employee,
        };
        AuthenticationService service = new(new FakeUserRepository(user));

        // Act
        AuthenticatedUser? result = await service.AuthenticateAsync(
            "admin",
            "secret",
            CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Ada Lovelace", result.EmployeeName);
        Assert.Equal(EmployeeRole.Admin, result.Role);
    }

    [Fact]
    public async Task AuthenticateAsync_RejectsUnknownUsername_WithGenericInvalidCredentials()
    {
        // Arrange
        AuthenticationService service = new(new FakeUserRepository(null));

        // Act
        AuthenticatedUser? result = await service.AuthenticateAsync(
            "unknown",
            "secret",
            CancellationToken.None);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task AuthenticateAsync_RejectsIncorrectPassword_WithGenericInvalidCredentials()
    {
        // Arrange
        Employee employee = new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Role = EmployeeRole.Admin,
        };
        User user = new()
        {
            IsActive = true,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Employee = employee,
        };
        AuthenticationService service = new(new FakeUserRepository(user));

        // Act
        AuthenticatedUser? result = await service.AuthenticateAsync(
            "admin",
            "incorrect",
            CancellationToken.None);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task AuthenticateAsync_RejectsDeactivatedUser_WithGenericInvalidCredentials()
    {
        // Arrange
        Employee employee = new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Role = EmployeeRole.Admin,
        };
        User user = new()
        {
            IsActive = false,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Employee = employee,
        };
        AuthenticationService service = new(new FakeUserRepository(user));

        // Act
        AuthenticatedUser? result = await service.AuthenticateAsync(
            "admin",
            "secret",
            CancellationToken.None);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task AuthenticateAsync_RecordsLastLoginAt_OnSuccess()
    {
        // Arrange
        Employee employee = new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Role = EmployeeRole.Admin,
        };
        User user = new()
        {
            IsActive = true,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Employee = employee,
        };
        AuthenticationService service = new(new FakeUserRepository(user));
        DateTimeOffset before = DateTimeOffset.UtcNow;

        // Act
        AuthenticatedUser? result = await service.AuthenticateAsync(
            "admin",
            "secret",
            CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(user.LastLoginAt);
        Assert.InRange(user.LastLoginAt.Value, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task AuthenticateAsync_StillSucceeds_WhenLastLoginTimestampConflicts()
    {
        // Arrange
        Employee employee = new()
        {
            FirstName = "Ada",
            LastName = "Lovelace",
            Role = EmployeeRole.Admin,
        };
        User user = new()
        {
            IsActive = true,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("secret"),
            Employee = employee,
        };
        FakeUserRepository repository = new(user)
        {
            SaveChangesException = new UserUpdateConflictException("conflict"),
        };
        AuthenticationService service = new(repository);

        // Act
        AuthenticatedUser? result = await service.AuthenticateAsync(
            "admin",
            "secret",
            CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Ada Lovelace", result.EmployeeName);
        Assert.NotNull(user.LastLoginAt);
    }

    private sealed class FakeUserRepository(User? user) : IUserRepository
    {
        public Exception? SaveChangesException { get; set; }

        public Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken) =>
            Task.FromResult(user);

        public Task<User?> FindByIdWithEmployeeAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(user);

        public Task<UserSession?> FindSessionByIdAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult<UserSession?>(null);

        public Task<List<User>> GetPageAsync(
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult(new List<User>());

        public Task<int> CountAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<bool> ExistsByUsernameAsync(
            string username,
            Guid? excludeUserId,
            CancellationToken cancellationToken) =>
            Task.FromResult(user is not null);

        public Task<bool> ExistsByEmployeeIdAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(user?.EmployeeId == employeeId);

        public Task AddAsync(User user, CancellationToken cancellationToken) => Task.CompletedTask;

        public void Remove(User user)
        {
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (SaveChangesException is not null)
            {
                throw SaveChangesException;
            }

            return Task.CompletedTask;
        }
    }
}
