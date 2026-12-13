using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class GetSaleDetailTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetSaleAsync_AllowsOwnerAndAssignedRideVisibility(
        bool registeredByOperator)
    {
        // Arrange
        var employeeId = Guid.CreateVersion7();
        var otherEmployeeId = Guid.CreateVersion7();
        var rideId = Guid.CreateVersion7();
        var saleId = Guid.CreateVersion7();
        DateTimeOffset saleDate = new(2026, 12, 11, 18, 30, 0, TimeSpan.Zero);
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-DETAIL-001",
            Email = "ada@example.com",
            Phone = "555-0100",
        };
        Ride ride = new()
        {
            Id = rideId,
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Employee registeringEmployee = new()
        {
            Id = registeredByOperator ? employeeId : otherEmployeeId,
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-001",
            Email = "grace@example.com",
            Role = EmployeeRole.RideOperator,
        };
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            Buyer = buyer,
            EmployeeId = registeringEmployee.Id,
            Employee = registeringEmployee,
            SaleDate = saleDate,
            TotalAmount = 25.25m,
        };
        sale.Tickets.Add(new Ticket
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = rideId,
            Ride = ride,
            TicketCode = "AP-20261211-AAAAAAAA",
            UsageDate = new DateOnly(2026, 12, 12),
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        });
        FakeSaleRepository repository = new()
        {
            Sale = sale,
            AssignedRideIds = registeredByOperator ? [] : [rideId],
        };
        SaleService service = CreateService(repository);

        // Act
        SaleDetailResponse detail = await service.GetSaleAsync(
            employeeId,
            saleId,
            CancellationToken.None);

        // Assert
        Assert.Equal(saleId, detail.Id);
        Assert.Equal("Grace Hopper", detail.EmployeeName);
        Assert.Equal("Ada", detail.Buyer.FirstName);
        Assert.Equal("DOC-DETAIL-001", detail.Buyer.DocumentNumber);
        Assert.Equal(saleDate, detail.SaleDate);
        Assert.Equal(25.25m, detail.TotalAmount);
        SaleTicketResponse ticket = Assert.Single(detail.Tickets);
        Assert.Equal("AP-20261211-AAAAAAAA", ticket.TicketCode);
        Assert.Equal("Carrusel", ticket.RideName);
        Assert.Equal(new DateOnly(2026, 12, 12), ticket.UsageDate);
        Assert.Equal(new TimeOnly(10, 0), ticket.UsageTime);
        Assert.Equal(25.25m, ticket.UnitPrice);
        Assert.Equal(1, repository.FindSaleCalls);
    }

    [Fact]
    public async Task GetSaleAsync_ThrowsNotFoundForMissingSale()
    {
        // Arrange
        FakeSaleRepository repository = new() { Sale = null };
        SaleService service = CreateService(repository);

        // Act
        SaleNotFoundException exception = await Assert.ThrowsAsync<SaleNotFoundException>(
            () => service.GetSaleAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                CancellationToken.None));

        // Assert
        Assert.Equal("La venta no existe o fue cancelada.", exception.Message);
    }

    [Fact]
    public async Task GetSaleAsync_ThrowsForbiddenForUnrelatedSale()
    {
        // Arrange
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = Guid.CreateVersion7(),
            EmployeeId = Guid.CreateVersion7(),
            SaleDate = new DateTimeOffset(2026, 12, 11, 18, 30, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        FakeSaleRepository repository = new() { Sale = sale };
        SaleService service = CreateService(repository);

        // Act
        SaleAccessDeniedException exception = await Assert.ThrowsAsync<SaleAccessDeniedException>(
            () => service.GetSaleAsync(
                Guid.CreateVersion7(),
                saleId,
                CancellationToken.None));

        // Assert
        Assert.Equal("No tienes acceso a esta venta.", exception.Message);
    }

    private static SaleService CreateService(FakeSaleRepository repository)
    {
        ParkClock parkClock = new(
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 11, 18, 0, 0, TimeSpan.Zero)),
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        return new SaleService(repository, parkClock, new TicketCodeGenerator());
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeSaleRepository : ISaleRepository
    {
        public Sale? Sale { get; init; }

        public List<Guid> AssignedRideIds { get; init; } = [];

        public int FindSaleCalls { get; private set; }

        public Task<Sale?> FindAccessibleSaleAsync(
            Guid saleId,
            Guid employeeId,
            CancellationToken cancellationToken)
        {
            FindSaleCalls++;
            if (Sale is null)
            {
                return Task.FromResult<Sale?>(null);
            }

            bool accessible = Sale.EmployeeId == employeeId
                || Sale.Tickets.Any(ticket => AssignedRideIds.Contains(ticket.RideId));
            return Task.FromResult(accessible ? Sale : null);
        }

        public Task<bool> SaleExistsAsync(Guid saleId, CancellationToken cancellationToken) =>
            Task.FromResult(Sale is not null);

        public Task<Sale?> FindSaleForActionReadAsync(
            Guid saleId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Sale?>(null);

        public Task<Sale?> FindSaleForActionAsync(
            Guid saleId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Sale?>(null);

        public Task<HashSet<Guid>> GetAssignedRideIdsAsync(
            Guid employeeId,
            IReadOnlyCollection<Guid> rideIds,
            CancellationToken cancellationToken) =>
            Task.FromResult(AssignedRideIds.ToHashSet());

        public void RemoveTicket(Ticket ticket)
        {
        }

        public void RemoveSale(Sale sale)
        {
        }

        public Task<Buyer?> FindBuyerAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Buyer?>(null);

        public Task<int> CountAsync(
            Guid employeeId,
            string? search,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<List<SaleListRow>> GetPageAsync(
            Guid employeeId,
            string? search,
            int skip,
            int take,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<SaleListRow>>([]);

        public Task<List<Ride>> GetActiveAssignedRidesAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<Ride>>([]);

        public Task<Ride?> FindAssignedRideAsync(
            Guid rideId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Ride?>(null);

        public Task<List<RideSchedule>> GetSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<RideSchedule>>([]);

        public Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
            Guid rideId,
            DateOnly usageDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(new Dictionary<TimeOnly, int>());

        public Task<Dictionary<SaleSlotKey, int>> CountActiveTicketsAsync(
            IReadOnlyCollection<SaleSlotKey> slots,
            CancellationToken cancellationToken) =>
            Task.FromResult(new Dictionary<SaleSlotKey, int>());

        public Task<IRideWriteLock> LockRidesAsync(
            IReadOnlyCollection<Guid> rideIds,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(Sale sale, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
