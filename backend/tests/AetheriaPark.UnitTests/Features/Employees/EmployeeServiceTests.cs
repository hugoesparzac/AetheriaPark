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

    private sealed class FakeEmployeeRepository : IEmployeeRepository
    {
        public List<Employee> Added { get; } = [];

        public int SaveChangesCount { get; private set; }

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
