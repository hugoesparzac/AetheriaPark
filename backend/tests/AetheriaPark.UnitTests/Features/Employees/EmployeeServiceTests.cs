using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Data.Features.Employees;

namespace AetheriaPark.UnitTests.Features.Employees;

public sealed class EmployeeServiceTests
{
    [Fact]
    public async Task CreateAsync_TrimsNamesDocumentEmailAndPhone()
    {
        // Arrange
        FakeEmployeeRepository repository = new();
        EmployeeService service = new(repository);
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
        EmployeeService service = new(repository);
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
        EmployeeService service = new(repository);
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
        EmployeeService service = new(repository);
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
}
