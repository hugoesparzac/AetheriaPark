using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;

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

    private static EmployeeService CreateService(FakeEmployeeRepository employeeRepository) =>
        new(employeeRepository, new FakeRideRepository());

    private sealed class FakeEmployeeRepository : IEmployeeRepository
    {
        public List<Employee> Added { get; } = [];

        public List<string> ExistingDocumentNumbers { get; } = [];

        public List<string> ExistingEmails { get; } = [];

        public int SaveChangesCount { get; private set; }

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
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRideRepository : IRideRepository
    {
        public List<Ride> Rides { get; } = [];

        public Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken) =>
            Task.FromResult(Rides.SingleOrDefault(ride => ride.Id == rideId));

        public Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Rides.ToList());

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

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
