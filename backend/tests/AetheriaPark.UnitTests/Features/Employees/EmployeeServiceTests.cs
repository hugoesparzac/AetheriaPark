using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.UnitTests.Features.Employees;

public sealed class EmployeeServiceTests
{
    [Fact]
    public async Task CreateAsync_TrimsNamesDocumentEmailAndPhone()
    {
        // Arrange
        FakeEmployeeRepository repository = new();
        EmployeeService service = CreateService(repository);
        EmployeeRequest request = new(
            FirstName: "  Ada  ",
            LastName: "  Lovelace  ",
            DocumentNumber: "  DOC-001  ",
            Email: "  ADA@EXAMPLE.COM  ",
            Phone: "  555-0100  ",
            Role: "RideOperator");

        // Act
        EmployeeResponse created = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        Employee persisted = Assert.Single(repository.Added);
        Assert.NotEqual(Guid.Empty, persisted.Id);
        Assert.Equal("Ada", persisted.FirstName);
        Assert.Equal("Lovelace", persisted.LastName);
        Assert.Equal("DOC-001", persisted.DocumentNumber);
        Assert.Equal("ada@example.com", persisted.Email);
        Assert.Equal("555-0100", persisted.Phone);
        Assert.Equal(EmployeeRole.RideOperator, persisted.Role);
        Assert.Equal(persisted.Id, created.Id);
        Assert.Equal("Ada", created.FirstName);
        Assert.Equal("Lovelace", created.LastName);
        Assert.Equal("DOC-001", created.DocumentNumber);
        Assert.Equal("ada@example.com", created.Email);
        Assert.Equal("555-0100", created.Phone);
        Assert.Equal("RideOperator", created.Role);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task CreateAsync_AllowsRideOperatorWithNoAssignedRides()
    {
        // Arrange
        FakeEmployeeRepository repository = new();
        EmployeeService service = CreateService(repository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-002",
            Email: "grace@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: []);

        // Act
        EmployeeResponse created = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        Employee persisted = Assert.Single(repository.Added);
        Assert.Equal(EmployeeRole.RideOperator, persisted.Role);
        Assert.Empty(created.AssignedRides);
        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Theory]
    [InlineData("document")]
    [InlineData("email")]
    public async Task CreateAsync_RejectsDuplicateDocumentOrEmailIgnoringCaseAndWhitespace(
        string field)
    {
        // Arrange
        FakeEmployeeRepository repository = new();
        repository.ExistingDocumentNumbers.Add("DOC-001");
        repository.ExistingEmails.Add("ada@example.com");
        EmployeeService service = CreateService(repository);
        EmployeeRequest request = field switch
        {
            "document" => new EmployeeRequest(
                FirstName: "Ada",
                LastName: "Lovelace",
                DocumentNumber: "  doc-001  ",
                Email: "new@example.com",
                Phone: null,
                Role: "RideOperator"),
            "email" => new EmployeeRequest(
                FirstName: "Ada",
                LastName: "Lovelace",
                DocumentNumber: "DOC-999",
                Email: "  ADA@EXAMPLE.COM  ",
                Phone: null,
                Role: "RideOperator"),
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        if (field == "document")
        {
            EmployeeDocumentConflictException exception =
                await Assert.ThrowsAsync<EmployeeDocumentConflictException>(act);
            Assert.Equal(
                "Ya existe un empleado con ese número de documento.",
                exception.Message);
        }
        else
        {
            EmployeeEmailConflictException exception =
                await Assert.ThrowsAsync<EmployeeEmailConflictException>(act);
            Assert.Equal(
                "Ya existe un empleado con ese correo electrónico.",
                exception.Message);
        }

        Assert.Empty(repository.Added);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task CreateAsync_RejectsAdminWithRideAssignments()
    {
        // Arrange
        FakeEmployeeRepository repository = new();
        EmployeeService service = CreateService(repository);
        EmployeeRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "DOC-003",
            Email: "ada.admin@example.com",
            Phone: null,
            Role: "Admin",
            RideIds: [Guid.CreateVersion7()]);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        EmployeeRideAssignmentException exception =
            await Assert.ThrowsAsync<EmployeeRideAssignmentException>(act);
        Assert.Equal(
            "Un administrador no puede tener atracciones asignadas.",
            exception.Message);
        Assert.Empty(repository.Added);
        Assert.Equal(0, repository.SaveChangesCount);
    }

    [Fact]
    public async Task CreateAsync_RejectsUnknownOrRemovedRideAssignments()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        FakeRideRepository rideRepository = new();
        Ride existingRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 100m,
            IsActive = true,
        };
        rideRepository.Rides.Add(existingRide);
        EmployeeService service = new(employeeRepository, rideRepository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-004",
            Email: "grace.operator@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: [existingRide.Id, Guid.CreateVersion7()]);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        EmployeeRideAssignmentException exception =
            await Assert.ThrowsAsync<EmployeeRideAssignmentException>(act);
        Assert.Equal(
            "Una o más atracciones seleccionadas no existen o fueron eliminadas.",
            exception.Message);
        Assert.Empty(employeeRepository.Added);
        Assert.Equal(0, employeeRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_ReplacesAssignedRides()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        FakeRideRepository rideRepository = new();
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "DOC-005",
            Email = "grace.operator@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        employeeRepository.Employees.Add(employee);
        Ride oldRide = CreateRide("Montaña Rusa");
        Ride retainedRide = CreateRide("Carrusel");
        Ride newRide = CreateRide("Río Salvaje");
        rideRepository.Rides.AddRange([oldRide, retainedRide, newRide]);
        EmployeeRide oldAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = oldRide.Id,
        };
        EmployeeRide retainedAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = retainedRide.Id,
        };
        employeeRepository.Assignments.AddRange([oldAssignment, retainedAssignment]);
        EmployeeService service = new(employeeRepository, rideRepository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-005",
            Email: "grace.operator@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: [retainedRide.Id, newRide.Id]);

        // Act
        EmployeeResponse updated = await service.UpdateAsync(
            employee.Id,
            null,
            request,
            CancellationToken.None);

        // Assert
        EmployeeRide removed = Assert.Single(employeeRepository.RemovedAssignments);
        Assert.Same(oldAssignment, removed);
        Assert.DoesNotContain(retainedAssignment, employeeRepository.RemovedAssignments);
        EmployeeRide added = Assert.Single(employeeRepository.AddedAssignments);
        Assert.Equal(employee.Id, added.EmployeeId);
        Assert.Equal(newRide.Id, added.RideId);
        Assert.DoesNotContain(
            employeeRepository.Assignments,
            assignment => assignment.RideId == oldRide.Id);
        Assert.Contains(
            employeeRepository.Assignments,
            assignment => assignment.RideId == retainedRide.Id);
        Assert.Contains(
            employeeRepository.Assignments,
            assignment => assignment.RideId == newRide.Id);
        Assert.Collection(
            updated.AssignedRides,
            ride => Assert.Equal("Carrusel", ride.RideName),
            ride => Assert.Equal("Río Salvaje", ride.RideName));
        Assert.Equal(1, employeeRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_ClearsAssignedRidesWhenRoleBecomesAdmin()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        FakeRideRepository rideRepository = new();
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "DOC-006",
            Email = "grace.operator@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        employeeRepository.Employees.Add(employee);
        Ride firstRide = CreateRide("Montaña Rusa");
        Ride secondRide = CreateRide("Carrusel");
        rideRepository.Rides.AddRange([firstRide, secondRide]);
        EmployeeRide firstAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = firstRide.Id,
        };
        EmployeeRide secondAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = secondRide.Id,
        };
        employeeRepository.Assignments.AddRange([firstAssignment, secondAssignment]);
        EmployeeService service = new(employeeRepository, rideRepository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-006",
            Email: "grace.operator@example.com",
            Phone: null,
            Role: "Admin",
            RideIds: []);

        // Act
        EmployeeResponse updated = await service.UpdateAsync(
            employee.Id,
            null,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(2, employeeRepository.RemovedAssignments.Count);
        Assert.Contains(firstAssignment, employeeRepository.RemovedAssignments);
        Assert.Contains(secondAssignment, employeeRepository.RemovedAssignments);
        Assert.Empty(employeeRepository.AddedAssignments);
        Assert.Empty(employeeRepository.Assignments);
        Assert.Empty(updated.AssignedRides);
        Assert.Equal("Admin", updated.Role);
        Assert.Equal(1, employeeRepository.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateAsync_RejectsSelfDemotionFromAdminToRideOperator()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-007",
            Email = "ada.admin@example.com",
            Phone = null,
            Role = EmployeeRole.Admin,
        };
        employeeRepository.Employees.Add(employee);
        EmployeeService service = new(employeeRepository, new FakeRideRepository());
        EmployeeRequest request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "DOC-007",
            Email: "ada.admin@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: []);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            employee.Id,
            employee.Id,
            request,
            CancellationToken.None);

        // Assert
        EmployeeSelfDemotionException exception =
            await Assert.ThrowsAsync<EmployeeSelfDemotionException>(act);
        Assert.Equal(
            "No puedes cambiar tu propio rol de administrador a operador de atracciones.",
            exception.Message);
        Assert.Equal(EmployeeRole.Admin, employee.Role);
        Assert.Equal(0, employeeRepository.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteAsync_RejectsOwnEmployeeRecord()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-008",
            Email = "ada.admin@example.com",
            Phone = null,
            Role = EmployeeRole.Admin,
        };
        employeeRepository.Employees.Add(employee);
        EmployeeService service = new(employeeRepository, new FakeRideRepository());

        // Act
        Func<Task> act = () => service.DeleteAsync(
            employee.Id,
            employee.Id,
            CancellationToken.None);

        // Assert
        EmployeeSelfRemovalException exception =
            await Assert.ThrowsAsync<EmployeeSelfRemovalException>(act);
        Assert.Equal(
            "No puedes eliminar tu propio registro de empleado.",
            exception.Message);
        Employee remaining = Assert.Single(employeeRepository.Employees);
        Assert.Same(employee, remaining);
        Assert.Equal(0, employeeRepository.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteAsync_RemovesEmployeeAndLinkedUser()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "DOC-009",
            Email = "grace.operator@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        employeeRepository.Employees.Add(employee);
        User linkedUser = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            Username = "grace.hopper",
            PasswordHash = "hash",
            IsActive = true,
        };
        employeeRepository.LinkedUsers.Add(linkedUser);
        EmployeeService service = new(employeeRepository, new FakeRideRepository());

        // Act
        await service.DeleteAsync(employee.Id, null, CancellationToken.None);

        // Assert
        Assert.Empty(employeeRepository.Employees);
        Assert.Empty(employeeRepository.LinkedUsers);
        Assert.Contains(employee.Id, employeeRepository.RevokedEmployeeIds);
        Assert.Equal(1, employeeRepository.SaveChangesCount);
    }

    [Theory]
    [InlineData(EmployeeUniqueField.DocumentNumber)]
    [InlineData(EmployeeUniqueField.Email)]
    public async Task EmployeeService_TranslatesUniqueViolationToIdentifierConflict(
        EmployeeUniqueField field)
    {
        // Arrange
        FakeEmployeeRepository repository = new() { ThrowUniqueViolationOnSave = field };
        EmployeeService service = CreateService(repository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-010",
            Email: "grace.unique@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: []);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        if (field == EmployeeUniqueField.Email)
        {
            EmployeeEmailConflictException exception =
                await Assert.ThrowsAsync<EmployeeEmailConflictException>(act);
            Assert.Equal(
                "Ya existe un empleado con ese correo electrónico.",
                exception.Message);
            _ = Assert.IsType<EmployeeIdentifierUniqueViolationException>(
                exception.InnerException);
        }
        else
        {
            EmployeeDocumentConflictException exception =
                await Assert.ThrowsAsync<EmployeeDocumentConflictException>(act);
            Assert.Equal(
                "Ya existe un empleado con ese número de documento.",
                exception.Message);
            _ = Assert.IsType<EmployeeIdentifierUniqueViolationException>(
                exception.InnerException);
        }

        Assert.Equal(1, repository.SaveChangesCount);
    }

    [Fact]
    public async Task CreateAsync_DeduplicatesRepeatedRideAssignments()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new();
        FakeRideRepository rideRepository = new();
        Ride ride = CreateRide("Carrusel");
        rideRepository.Rides.Add(ride);
        EmployeeService service = new(employeeRepository, rideRepository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-DEDUP",
            Email: "dedup@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: [ride.Id, ride.Id]);

        // Act
        EmployeeResponse created = await service.CreateAsync(request, CancellationToken.None);

        // Assert
        EmployeeRide assignment = Assert.Single(employeeRepository.AddedAssignments);
        Assert.Equal(ride.Id, assignment.RideId);
        EmployeeRideResponse responseRide = Assert.Single(created.AssignedRides);
        Assert.Equal(ride.Id, responseRide.RideId);
    }

    [Fact]
    public async Task EmployeeService_TranslatesConcurrencyConflict()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new()
        {
            ThrowConcurrencyConflictOnSave = true,
        };
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "DOC-CONCURRENCY",
            Email = "concurrency@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        employeeRepository.Employees.Add(employee);
        EmployeeService service = new(employeeRepository, new FakeRideRepository());
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-CONCURRENCY",
            Email: "concurrency@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: []);

        // Act
        Func<Task> act = () => service.UpdateAsync(
            employee.Id,
            null,
            request,
            CancellationToken.None);

        // Assert
        EmployeeConcurrencyConflictException exception =
            await Assert.ThrowsAsync<EmployeeConcurrencyConflictException>(act);
        Assert.Equal(
            "El empleado fue modificado por otro usuario. Recarga e intenta nuevamente.",
            exception.Message);
        _ = Assert.IsType<EmployeeUpdateConflictException>(exception.InnerException);
    }

    [Fact]
    public async Task EmployeeService_TranslatesRideUniqueViolation()
    {
        // Arrange
        FakeEmployeeRepository employeeRepository = new()
        {
            ThrowRideUniqueViolationOnSave = true,
        };
        FakeRideRepository rideRepository = new();
        Ride ride = CreateRide("Carrusel");
        rideRepository.Rides.Add(ride);
        EmployeeService service = new(employeeRepository, rideRepository);
        EmployeeRequest request = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "DOC-RIDE-UNIQUE",
            Email: "ride.unique@example.com",
            Phone: null,
            Role: "RideOperator",
            RideIds: [ride.Id]);

        // Act
        Func<Task> act = () => service.CreateAsync(request, CancellationToken.None);

        // Assert
        EmployeeRideAssignmentException exception =
            await Assert.ThrowsAsync<EmployeeRideAssignmentException>(act);
        Assert.Equal("La asignación de atracción ya existe.", exception.Message);
        _ = Assert.IsType<EmployeeRideUniqueViolationException>(exception.InnerException);
    }

    private static EmployeeService CreateService(FakeEmployeeRepository employeeRepository) =>
        new(employeeRepository, new FakeRideRepository());

    private static Ride CreateRide(string name) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            TicketPrice = 100m,
            IsActive = true,
        };

    private sealed class FakeEmployeeRepository : IEmployeeRepository
    {
        public List<Employee> Added { get; } = [];

        public List<Employee> Employees { get; } = [];

        public List<EmployeeRide> Assignments { get; } = [];

        public List<EmployeeRide> AddedAssignments { get; } = [];

        public List<EmployeeRide> RemovedAssignments { get; } = [];

        public List<User> LinkedUsers { get; } = [];

        public List<Guid> RevokedEmployeeIds { get; } = [];

        public EmployeeUniqueField? ThrowUniqueViolationOnSave { get; init; }

        public bool ThrowConcurrencyConflictOnSave { get; init; }

        public bool ThrowRideUniqueViolationOnSave { get; init; }

        public List<string> ExistingDocumentNumbers { get; } = [];

        public List<string> ExistingEmails { get; } = [];

        public int SaveChangesCount { get; private set; }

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
            Task.FromResult(
                Assignments.Where(assignment => assignment.EmployeeId == employeeId).ToList());

        public Task AddRideAssignmentAsync(
            EmployeeRide assignment,
            CancellationToken cancellationToken)
        {
            Assignments.Add(assignment);
            AddedAssignments.Add(assignment);
            return Task.CompletedTask;
        }

        public void RemoveRideAssignment(EmployeeRide assignment)
        {
            _ = Assignments.Remove(assignment);
            RemovedAssignments.Add(assignment);
        }

        public void Remove(Employee employee) => _ = Employees.Remove(employee);

        public Task RevokeLinkedUserAsync(
            Guid employeeId,
            CancellationToken cancellationToken)
        {
            RevokedEmployeeIds.Add(employeeId);
            _ = LinkedUsers.RemoveAll(user => user.EmployeeId == employeeId);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsByDocumentAsync(
            string documentNumber,
            Guid? excludeEmployeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                ExistingDocumentNumbers.Any(existing =>
                    string.Equals(existing, documentNumber, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExistsByEmailAsync(
            string email,
            Guid? excludeEmployeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                ExistingEmails.Any(existing =>
                    string.Equals(existing, email, StringComparison.OrdinalIgnoreCase)));

        public Task AddAsync(Employee employee, CancellationToken cancellationToken)
        {
            Added.Add(employee);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveChangesCount++;
            if (ThrowConcurrencyConflictOnSave)
            {
                throw new EmployeeUpdateConflictException("Conflicto de actualización.");
            }

            if (ThrowRideUniqueViolationOnSave)
            {
                throw new EmployeeRideUniqueViolationException("Asignación duplicada.");
            }

            if (ThrowUniqueViolationOnSave is EmployeeUniqueField field)
            {
                throw new EmployeeIdentifierUniqueViolationException(
                    field,
                    "Identificador duplicado.",
                    new InvalidOperationException("Unique violation."));
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FakeRideRepository : IRideRepository
    {
        public List<Ride> Rides { get; } = [];

        public Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken) =>
            Task.FromResult(Rides.SingleOrDefault(ride => ride.Id == rideId));

        public Task<Ride?> FindAssignedByIdAsync(
            Guid rideId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Ride?>(null);

        public Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Rides.ToList());

        public Task<List<Ride>> GetPageAsync(
            Guid? assignedEmployeeId,
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult(Rides.Skip(skip).Take(take).ToList());

        public Task<int> CountAsync(
            Guid? assignedEmployeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Rides.Count);

        public Task<List<Ride>> GetAssignedAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<Ride>>([]);

        public Task<bool> ExistsByNameAsync(
            string name,
            Guid? excludeRideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task AddAsync(Ride ride, CancellationToken cancellationToken)
        {
            Rides.Add(ride);
            return Task.CompletedTask;
        }

        public void Remove(Ride ride) => Rides.Remove(ride);

        public Task ClearActiveAssignmentsAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task ClearActiveSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
