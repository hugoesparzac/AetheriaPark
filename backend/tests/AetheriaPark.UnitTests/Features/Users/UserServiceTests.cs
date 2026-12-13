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

    [Fact]
    public async Task UserService_UpdateAsync_PreventsSelfDeactivation()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.Admin);
        User existing = CreateUser(
            employee.Id,
            "admin",
            BCrypt.Net.BCrypt.HashPassword("Segura1!"),
            employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);
        UserUpdateRequest request = new(
            Username: "admin",
            Password: null,
            IsActive: false);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            existing.Id,
            existing.Id,
            request,
            CancellationToken.None);

        // Assert
        UserSelfDeactivationException exception =
            await Assert.ThrowsAsync<UserSelfDeactivationException>(act);
        Assert.Equal(
            "No puedes desactivar tu propia cuenta de acceso.",
            exception.Message);
        Assert.True(existing.IsActive);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_DeleteAsync_PreventsSelfRemoval()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.Admin);
        User existing = CreateUser(
            employee.Id,
            "admin",
            BCrypt.Net.BCrypt.HashPassword("Segura1!"),
            employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);

        // Act
        Func<Task> act = () => service.DeleteAsync(
            existing.Id,
            existing.Id,
            CancellationToken.None);

        // Assert
        UserSelfRemovalException exception =
            await Assert.ThrowsAsync<UserSelfRemovalException>(act);
        Assert.Equal(
            "No puedes eliminar tu propia cuenta de acceso.",
            exception.Message);
        Assert.Single(userRepository.Users);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_UpdateAsync_AllowsOwnCredentialUpdate()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.Admin);
        User existing = CreateUser(
            employee.Id,
            "admin",
            BCrypt.Net.BCrypt.HashPassword("Segura1!"),
            employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);
        UserUpdateRequest request = new(
            Username: "  admin.updated  ",
            Password: "NuevaSegura1!",
            IsActive: true);

        // Act
        UserResponse response = await service.UpdateAsync(
            existing.Id,
            existing.Id,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal("admin.updated", response.Username);
        Assert.True(response.IsActive);
        Assert.Equal("admin.updated", existing.Username);
        Assert.True(BCrypt.Net.BCrypt.Verify("NuevaSegura1!", existing.PasswordHash));
        Assert.Equal(1, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_CreateAsync_RejectsMissingStatus()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        UserService service = new(userRepository, employeeRepository);
        UserCreateRequest request = new(
            EmployeeId: employee.Id,
            Username: "grace.hopper",
            Password: "Segura1!",
            IsActive: null);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        UserStatusRequiredException exception =
            await Assert.ThrowsAsync<UserStatusRequiredException>(act);
        Assert.Equal("El estado de la cuenta es obligatorio.", exception.Message);
        Assert.Empty(userRepository.Users);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_UpdateAsync_RejectsMissingStatus()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        User existing = CreateUser(employee.Id, "grace.hopper", "hash", employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new();
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);
        UserUpdateRequest request = new(
            Username: "grace.hopper",
            Password: null,
            IsActive: null);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            existing.Id,
            Guid.CreateVersion7(),
            request,
            CancellationToken.None);

        // Assert
        UserStatusRequiredException exception =
            await Assert.ThrowsAsync<UserStatusRequiredException>(act);
        Assert.Equal("El estado de la cuenta es obligatorio.", exception.Message);
        Assert.True(existing.IsActive);
        Assert.Equal(0, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_CreateAsync_MapsUsernameRaceToConflict()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new()
        {
            SaveChangesException = new UserUsernameUniqueViolationException("duplicate"),
        };
        UserService service = new(userRepository, employeeRepository);
        UserCreateRequest request = new(
            EmployeeId: employee.Id,
            Username: "grace.hopper",
            Password: "Segura1!",
            IsActive: true);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        UserUsernameConflictException exception =
            await Assert.ThrowsAsync<UserUsernameConflictException>(act);
        Assert.Equal("Ya existe una cuenta con ese nombre de usuario.", exception.Message);
        Assert.IsType<UserUsernameUniqueViolationException>(exception.InnerException);
        Assert.Equal(1, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_CreateAsync_MapsEmployeeAccountRaceToConflict()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new()
        {
            SaveChangesException = new UserEmployeeUniqueViolationException("duplicate"),
        };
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
        Assert.IsType<UserEmployeeUniqueViolationException>(exception.InnerException);
        Assert.Equal(1, userRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UserService_UpdateAsync_MapsConcurrencyConflict()
    {
        // Arrange
        Employee employee = CreateEmployee(EmployeeRole.RideOperator);
        User existing = CreateUser(employee.Id, "grace.hopper", "hash", employee);
        FakeEmployeeRepository employeeRepository = new();
        employeeRepository.Employees.Add(employee);
        FakeUserRepository userRepository = new()
        {
            SaveChangesException = new UserUpdateConflictException("conflict"),
        };
        userRepository.Users.Add(existing);
        UserService service = new(userRepository, employeeRepository);
        UserUpdateRequest request = new(
            Username: "grace.hopper",
            Password: null,
            IsActive: true);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            existing.Id,
            Guid.CreateVersion7(),
            request,
            CancellationToken.None);

        // Assert
        UserConcurrencyConflictException exception =
            await Assert.ThrowsAsync<UserConcurrencyConflictException>(act);
        Assert.Equal(
            "La cuenta fue modificada por otro usuario. Recarga e intenta nuevamente.",
            exception.Message);
        Assert.IsType<UserUpdateConflictException>(exception.InnerException);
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

        public Exception? SaveChangesException { get; set; }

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

        public Task<UserSession?> FindSessionByIdAsync(
            Guid userId,
            CancellationToken cancellationToken)
        {
            User? user = Users.SingleOrDefault(candidate => candidate.Id == userId);
            return Task.FromResult(
                user is null
                    || !user.IsActive
                    || user.Employee is null
                    || user.Employee.DeletedAt is not null
                    ? null
                    : new UserSession(
                        user.Id,
                        user.EmployeeId,
                        $"{user.Employee.FirstName} {user.Employee.LastName}",
                        user.Employee.Role));
        }

        public Task<List<User>> GetPageAsync(
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult(Users.Skip(skip).Take(take).ToList());

        public Task<int> CountAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Users.Count);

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

        public void Remove(User user) => Users.Remove(user);

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            if (SaveChangesException is not null)
            {
                throw SaveChangesException;
            }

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

        public Task<List<Employee>> GetPageAsync(
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult(Employees.Skip(skip).Take(take).ToList());

        public Task<int> CountAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Employees.Count);

        public Task<List<Employee>> GetAvailableForAccountAsync(
            CancellationToken cancellationToken) =>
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
