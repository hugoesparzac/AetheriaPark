using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.UnitTests.Features.Auth;

public sealed class SessionValidatorTests
{
    public static IEnumerable<object[]> AccountStates()
    {
        yield return ["active"];
        yield return ["inactive"];
        yield return ["account_removed"];
        yield return ["employee_removed"];
    }

    [Theory]
    [MemberData(nameof(AccountStates))]
    public async Task SessionValidator_RejectsInactiveOrRemovedAccount_AndProjectsCurrentEmployeeRole(
        string state)
    {
        // Arrange
        Employee? employee = null;
        User? user = null;
        if (state != "account_removed")
        {
            employee = new Employee
            {
                Id = Guid.CreateVersion7(),
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "ADMIN-001",
                Email = "admin@aetheria.park",
                Role = EmployeeRole.Admin,
            };
            user = new User
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employee.Id,
                Username = "admin",
                PasswordHash = "hash",
                IsActive = state != "inactive",
                Employee = employee,
            };
            if (state == "employee_removed")
            {
                employee.DeletedAt = DateTimeOffset.UtcNow;
            }
        }

        FakeUserRepository userRepository = new(user);
        SessionValidator validator = new(userRepository);

        // Act
        AuthenticatedUser? result = await validator.ValidateAsync(
            user?.Id ?? Guid.CreateVersion7(),
            CancellationToken.None);

        // Assert
        if (state == "active")
        {
            Assert.NotNull(result);
            Assert.NotNull(employee);
            Assert.NotNull(user);
            Assert.Equal(employee.Id, result.EmployeeId);
            Assert.Equal("Ada Lovelace", result.EmployeeName);
            Assert.Equal(EmployeeRole.Admin, result.Role);
            Assert.Equal(user.Id, result.UserId);
        }
        else
        {
            Assert.Null(result);
        }
    }

    private sealed class FakeUserRepository(User? user) : IUserRepository
    {
        public Task<User?> FindByUsernameAsync(
            string username,
            CancellationToken cancellationToken) =>
            Task.FromResult<User?>(null);

        public Task<User?> FindByIdWithEmployeeAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(user);

        public Task<UserSession?> FindSessionByIdAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                user is null
                    || user.Id != userId
                    || !user.IsActive
                    || user.Employee is null
                    || user.Employee.DeletedAt is not null
                    ? null
                    : new UserSession(
                        user.Id,
                        user.EmployeeId,
                        $"{user.Employee.FirstName} {user.Employee.LastName}",
                        user.Employee.Role));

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
            Task.FromResult(false);

        public Task<bool> ExistsByEmployeeIdAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task AddAsync(User user, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public void Remove(User user)
        {
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
