using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class GetSalesPageTests
{
    [Fact]
    public async Task GetSalesPageAsync_TrimsSearchAndMapsPagedRows()
    {
        // Arrange
        DateTimeOffset saleDate = new(2026, 12, 11, 18, 30, 0, TimeSpan.Zero);
        var employeeId = Guid.CreateVersion7();
        FakeSaleRepository repository = new()
        {
            TotalCount = 11,
            Rows =
            [
                new SaleListRow(
                    Guid.CreateVersion7(),
                    "Ada",
                    "Lovelace",
                    "DOC-001",
                    saleDate,
                    45.50m,
                    2),
            ],
        };
        SaleService service = CreateService(repository);

        // Act
        PagedResult<SaleListItemResponse> result = await service.GetSalesPageAsync(
            employeeId,
            page: 2,
            pageSize: 10,
            search: "  ada  ",
            CancellationToken.None);

        // Assert
        Assert.Equal("ada", repository.LastSearch);
        Assert.Equal(employeeId, repository.LastEmployeeId);
        Assert.Equal(10, repository.LastSkip);
        Assert.Equal(10, repository.LastTake);
        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(11, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
        SaleListItemResponse item = Assert.Single(result.Items);
        Assert.Equal("Ada Lovelace", item.BuyerFullName);
        Assert.Equal("DOC-001", item.BuyerDocumentNumber);
        Assert.Equal(saleDate, item.SaleDate);
        Assert.Equal(45.50m, item.TotalAmount);
        Assert.Equal(2, item.TicketCount);
    }

    [Fact]
    public async Task GetSalesPageAsync_UsesOverflowSafeSkipForExtremePage()
    {
        // Arrange
        FakeSaleRepository repository = new();
        SaleService service = CreateService(repository);

        // Act
        _ = await service.GetSalesPageAsync(
            Guid.CreateVersion7(),
            page: int.MaxValue,
            pageSize: 100,
            search: null,
            CancellationToken.None);

        // Assert
        Assert.Equal(int.MaxValue, repository.LastSkip);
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
        public int TotalCount { get; init; }

        public List<SaleListRow> Rows { get; init; } = [];

        public Guid LastEmployeeId { get; private set; }

        public string? LastSearch { get; private set; }

        public int LastSkip { get; private set; }

        public int LastTake { get; private set; }

        public Task<int> CountAsync(
            Guid employeeId,
            string? search,
            CancellationToken cancellationToken)
        {
            LastEmployeeId = employeeId;
            LastSearch = search;
            return Task.FromResult(TotalCount);
        }

        public Task<List<SaleListRow>> GetPageAsync(
            Guid employeeId,
            string? search,
            int skip,
            int take,
            CancellationToken cancellationToken)
        {
            LastEmployeeId = employeeId;
            LastSearch = search;
            LastSkip = skip;
            LastTake = take;
            return Task.FromResult(Rows);
        }

        public Task<Sale?> FindAccessibleSaleAsync(
            Guid saleId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Sale?>(null);

        public Task<bool> SaleExistsAsync(Guid saleId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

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
            Task.FromResult<HashSet<Guid>>([]);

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
