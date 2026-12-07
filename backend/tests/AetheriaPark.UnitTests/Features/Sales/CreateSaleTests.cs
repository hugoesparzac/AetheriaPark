using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class CreateSaleTests
{
    [Fact]
    public async Task CreateSale_SnapshotsPricesAndComputesTotal()
    {
        // Arrange
        FixedTimeProvider timeProvider = new(
            new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        ParkClock parkClock = new(
            timeProvider,
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-SALE-001",
            Email = "ada@example.com",
            Phone = "555-0100",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        FakeSaleRepository saleRepository = new()
        {
            Buyer = buyer,
            AssignedRide = ride,
        };
        SaleService saleService = new(saleRepository, parkClock);
        var employeeId = Guid.CreateVersion7();
        SaleRequest request = new(
            buyer.Id,
            [
                new SaleTicketRequest(
                    ride.Id,
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(18, 30)),
                new SaleTicketRequest(
                    ride.Id,
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(18, 30)),
            ]);

        // Act
        SaleResponse response = await saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(50.50m, response.TotalAmount);
        Assert.Equal(buyer.Id, response.Buyer.Id);
        Assert.Equal("Ada", response.Buyer.FirstName);
        Assert.Equal(2, response.Tickets.Count);
        Assert.All(
            response.Tickets,
            ticket =>
            {
                Assert.Equal(ride.Id, ticket.RideId);
                Assert.Equal("Carrusel", ticket.RideName);
                Assert.Equal(new DateOnly(2026, 12, 7), ticket.UsageDate);
                Assert.Equal(new TimeOnly(18, 30), ticket.UsageTime);
                Assert.Equal(25.25m, ticket.UnitPrice);
                Assert.Matches("^AP-20261207-[A-Z0-9]{8}$", ticket.TicketCode);
            });
        Assert.Equal(
            2,
            response.Tickets
                .Select(ticket => ticket.TicketCode)
                .Distinct(StringComparer.Ordinal)
                .Count());

        Sale addedSale = Assert.Single(saleRepository.AddedSales);
        Assert.Equal(employeeId, addedSale.EmployeeId);
        Assert.Equal(buyer.Id, addedSale.BuyerId);
        Assert.Equal(50.50m, addedSale.TotalAmount);
        Assert.Equal(2, addedSale.Tickets.Count);
        Assert.All(
            addedSale.Tickets,
            ticket => Assert.Equal(25.25m, ticket.UnitPrice));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeSaleRepository : ISaleRepository
    {
        public Buyer? Buyer { get; init; }

        public Ride? AssignedRide { get; init; }

        public List<Sale> AddedSales { get; } = [];

        public Task<Buyer?> FindBuyerAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Buyer);

        public Task<List<Ride>> GetActiveAssignedRidesAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<Ride>>([]);

        public Task<Ride?> FindAssignedRideAsync(
            Guid rideId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(AssignedRide);

        public Task<List<RideSchedule>> GetSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<RideSchedule>>([]);

        public Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
            Guid rideId,
            DateOnly usageDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(new Dictionary<TimeOnly, int>());

        public Task<int> CountActiveTicketsAsync(
            Guid rideId,
            DateOnly usageDate,
            TimeOnly usageTime,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<IRideWriteLock> LockRidesAsync(
            IReadOnlyCollection<Guid> rideIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IRideWriteLock>(new FakeRideWriteLock());

        public Task AddAsync(Sale sale, CancellationToken cancellationToken)
        {
            AddedSales.Add(sale);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class FakeRideWriteLock : IRideWriteLock
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
