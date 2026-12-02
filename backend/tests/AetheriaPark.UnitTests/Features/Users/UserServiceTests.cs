using AetheriaPark.Business.Features.Users;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.UnitTests.Features.Users;

public sealed class UserServiceTests
{
    [Fact]
    public async Task UserService_CreateAsync_TrimsUsernameAndHashesPassword_WhenEmployeeIsEligible()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        UserService service = new(userRepository, employeeRepository);
        UserCreateRequest request = new(
            EmployeeId: employee.Id,
            Username: "  grace.hopper  ",
            Password: "Segura1!",
            IsActive: true);

        // Act
        UserResponse response = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(employee.Id, response.EmployeeId);
        Assert.Equal("Grace Hopper", response.EmployeeName);
        Assert.Equal("RideOperator", response.Role);
        Assert.Equal("grace.hopper", response.Username);
        Assert.True(response.IsActive);
        Assert.Null(response.LastLoginAt);
        User created = Assert.Single(userRepository.Users);
        Assert.Equal(employee.Id, created.EmployeeId);
        Assert.Equal("grace.hopper", created.Username);
        Assert.NotEqual("Segura1!", created.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("Segura1!", created.PasswordHash));
        Assert.True(created.IsActive);
        Assert.Equal(1, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_CreateAsync_RejectsUnknownEmployee()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        FakeUserRepository userRepository = new();
        UserService service = new(userRepository, employeeRepository);
        UserCreateRequest request = new(
            EmployeeId: Guid.CreateVersion7(),
            Username: "grace.hopper",
            Password: "Segura1!",
            IsActive: true);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        UserEmployeeNotFoundException exception =
            await Assert.ThrowsAsync<UserEmployeeNotFoundException>(act);
        Assert.Equal("El empleado no existe o fue eliminado.", exception.Message);
        Assert.Empty(userRepository.Users);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_CreateAsync_RejectsEmployeeThatAlreadyHasAnAccount()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(CreateUser(employee.Id, "existing.account"));
        UserService service = new(userRepository, employeeRepository);
        UserCreateRequest request = new(
            EmployeeId: employee.Id,
            Username: "grace.hopper",
            Password: "Segura1!",
            IsActive: true);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        UserEmployeeAccountConflictException exception =
            await Assert.ThrowsAsync<UserEmployeeAccountConflictException>(act);
        Assert.Equal("El empleado ya tiene una cuenta de acceso.", exception.Message);
        Assert.Single(userRepository.Users);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_CreateAsync_RejectsDuplicateUsernameIgnoringCase()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(CreateUser(Guid.CreateVersion7(), "GRACE.HOPPER"));
        UserService service = new(userRepository, employeeRepository);
        UserCreateRequest request = new(
            EmployeeId: employee.Id,
            Username: "  grace.hopper  ",
            Password: "Segura1!",
            IsActive: true);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        UserUsernameConflictException exception =
            await Assert.ThrowsAsync<UserUsernameConflictException>(act);
        Assert.Equal("Ya existe una cuenta con ese nombre de usuario.", exception.Message);
        Assert.Single(userRepository.Users);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_UpdateAsync_KeepsPasswordWhenBlank()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        string originalHash = BCrypt.Net.BCrypt.HashPassword("Original1!");
        User existing = CreateUser(employee.Id, "grace.hopper", originalHash, employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);
        UserUpdateRequest request = new(
            Username: "  grace.updated  ",
            Password: null,
            IsActive: true);

        // Act
        UserResponse response = await service.UpdateAsync(
            existing.Id,
            Guid.CreateVersion7(),
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal("grace.updated", response.Username);
        Assert.Equal("Grace Hopper", response.EmployeeName);
        Assert.Equal("RideOperator", response.Role);
        Assert.True(response.IsActive);
        Assert.Equal("grace.updated", existing.Username);
        Assert.Equal(originalHash, existing.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("Original1!", existing.PasswordHash));
        Assert.Equal(1, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_UpdateAsync_HashesReplacementPassword()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        string originalHash = BCrypt.Net.BCrypt.HashPassword("Original1!");
        User existing = CreateUser(employee.Id, "grace.hopper", originalHash, employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);
        UserUpdateRequest request = new(
            Username: "grace.hopper",
            Password: "NuevaSegura1!",
            IsActive: true);

        // Act
        UserResponse response = await service.UpdateAsync(
            existing.Id,
            Guid.CreateVersion7(),
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal("grace.hopper", response.Username);
        Assert.NotEqual(originalHash, existing.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("NuevaSegura1!", existing.PasswordHash));
        Assert.False(BCrypt.Net.BCrypt.Verify("Original1!", existing.PasswordHash));
        Assert.Equal(1, userRepository.SaveChangesCount);
    }

    private static Employee CreateEmployee(EmployeeRole role) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-001",
            Email = "grace@example.com",
            Role = role,
        };

    private static User CreateUser(
        Guid employeeId,
        string username,
        string passwordHash = "hash",
        Employee? employee = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            Username = username,
            PasswordHash = passwordHash,
            IsActive = true,
            Employee = employee ?? CreateEmployee(EmployeeRole.RideOperator),
        };

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> Users { get; } = [];

        public int SaveChangesCount { get; private set; }

        public Task<User?> FindByUsernameAsync(
            string username,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Users.SingleOrDefault(user =>
                    string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)));

        public Task<User?> FindByIdWithEmployeeAsync(
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Users.SingleOrDefault(user => user.Id == userId));

        public Task<bool> ExistsByUsernameAsync(
            string username,
            Guid? excludeUserId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Users.Any(user =>
                    string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)
                    && (excludeUserId is null || user.Id != excludeUserId)));

        public Task<bool> ExistsByEmployeeIdAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Users.Any(user => user.EmployeeId == employeeId));

        public Task AddAsync(User user, CancellationToken cancellationToken)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEmployeeRepository : IEmployeeRepository
    {
        public List<Employee> Employees { get; } = [];

        public Task<Employee?> FindByIdAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                Employees.SingleOrDefault(employee => employee.Id == employeeId));

        public Task<Employee?> FindByIdWithRidesAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            FindByIdAsync(employeeId, cancellationToken);

        public Task<List<Employee>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Employees.ToList());

        public Task<List<EmployeeRide>> GetActiveRideAssignmentsAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(new List<EmployeeRide>());

        public Task<bool> ExistsByDocumentAsync(
            string documentNumber,
            Guid? excludeEmployeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<bool> ExistsByEmailAsync(
            string email,
            Guid? excludeEmployeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task AddAsync(Employee employee, CancellationToken cancellationToken)
        {
            Employees.Add(employee);
            return Task.CompletedTask;
        }

        public Task AddRideAssignmentAsync(
            EmployeeRide assignment,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public void RemoveRideAssignment(EmployeeRide assignment)
        {
        }

        public Task RevokeLinkedUserAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public void Remove(Employee employee)
        {
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
