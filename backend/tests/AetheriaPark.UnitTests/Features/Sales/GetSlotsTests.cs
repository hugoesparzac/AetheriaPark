using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Sales;

public sealed class GetSlotsTests
{
    [Fact]
    public void GetContext_UsesParkLocalDate()
    {
        // Arrange
        (SaleService saleService, _, _, _) = CreateFixture(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));

        // Act
        SaleContextResponse context = saleService.GetContext();

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 7), context.ParkDate);
        Assert.Equal(new DateOnly(2026, 12, 14), context.WindowEndDate);
    }

    [Fact]
    public async Task GetSlots_FlagsPastSlotsOnCurrentParkDate()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository repository, Ride ride, Guid employeeId) =
            CreateFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        var parkDate = new DateOnly(2026, 12, 7);
        repository.Schedules =
        [
            CreateSchedule(
                ride.Id,
                null,
                new TimeOnly(10, 0),
                new TimeOnly(14, 0),
                slotDurationMinutes: 30,
                slotCapacity: 5),
        ];
        repository.TicketCounts[new TimeOnly(10, 30)] = 2;

        // Act
        IReadOnlyList<SaleSlotResponse> slots = await saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            parkDate,
            CancellationToken.None);

        // Assert
        Assert.Equal(8, slots.Count);
        Assert.Equal(new TimeOnly(10, 0), slots[0].StartTime);
        Assert.True(slots[0].IsPast);
        Assert.Equal(5, slots[0].Remaining);
        SaleSlotResponse tenThirty = slots.Single(slot =>
            slot.StartTime == new TimeOnly(10, 30));
        Assert.True(tenThirty.IsPast);
        Assert.Equal(3, tenThirty.Remaining);
        SaleSlotResponse noon = slots.Single(slot => slot.StartTime == new TimeOnly(12, 0));
        Assert.False(noon.IsPast);
        Assert.Equal(new TimeOnly(13, 30), slots[^1].StartTime);
        Assert.False(slots[^1].IsPast);
    }

    [Fact]
    public async Task GetSlots_RejectsDatesOutsideWindow()
    {
        // Arrange
        (SaleService saleService, _, Ride ride, Guid employeeId) =
            CreateFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));

        // Act
        Func<Task> yesterdayAct = () => saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            new DateOnly(2026, 12, 6),
            CancellationToken.None);
        Func<Task> beyondWindowAct = () => saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            new DateOnly(2026, 12, 15),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleDateWindowException>(yesterdayAct);
        _ = await Assert.ThrowsAsync<SaleDateWindowException>(beyondWindowAct);
    }

    [Fact]
    public async Task GetSlots_RejectsInactiveRide()
    {
        // Arrange
        (SaleService saleService, _, Ride ride, Guid employeeId) =
            CreateFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        ride.IsActive = false;

        // Act
        Func<Task> act = () => saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            new DateOnly(2026, 12, 8),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleRideUnavailableException>(act);
    }

    [Fact]
    public async Task GetSlots_RejectsUnassignedRide()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository repository, Ride ride, Guid employeeId) =
            CreateFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        repository.AssignedRide = null;

        // Act
        Func<Task> act = () => saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            new DateOnly(2026, 12, 8),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<RideAccessDeniedException>(act);
    }

    [Fact]
    public async Task GetSlots_FiltersSchedulesByDayOfWeek()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository repository, Ride ride, Guid employeeId) =
            CreateFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        var usageDate = new DateOnly(2026, 12, 8);
        short matchingDay = (short)usageDate.DayOfWeek;
        short otherDay = (short)(((int)usageDate.DayOfWeek + 1) % 7);
        repository.Schedules =
        [
            CreateSchedule(
                ride.Id,
                null,
                new TimeOnly(8, 0),
                new TimeOnly(9, 0),
                slotDurationMinutes: 30,
                slotCapacity: 5),
            CreateSchedule(
                ride.Id,
                matchingDay,
                new TimeOnly(10, 0),
                new TimeOnly(11, 0),
                slotDurationMinutes: 30,
                slotCapacity: 5),
            CreateSchedule(
                ride.Id,
                otherDay,
                new TimeOnly(15, 0),
                new TimeOnly(16, 0),
                slotDurationMinutes: 30,
                slotCapacity: 5),
        ];

        // Act
        IReadOnlyList<SaleSlotResponse> slots = await saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            usageDate,
            CancellationToken.None);

        // Assert
        Assert.Equal(
            [new TimeOnly(8, 0), new TimeOnly(8, 30), new TimeOnly(10, 0), new TimeOnly(10, 30)],
            slots.Select(slot => slot.StartTime));
        Assert.All(slots, slot => Assert.False(slot.IsPast));
    }

    [Fact]
    public async Task GetSlots_ReturnsEmptyWithoutMatchingSchedule()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository repository, Ride ride, Guid employeeId) =
            CreateFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        repository.Schedules = [];

        // Act
        IReadOnlyList<SaleSlotResponse> slots = await saleService.GetSlotsAsync(
            employeeId,
            ride.Id,
            new DateOnly(2026, 12, 8),
            CancellationToken.None);

        // Assert
        Assert.Empty(slots);
    }

    private static RideSchedule CreateSchedule(
        Guid rideId,
        short? dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int slotDurationMinutes,
        int slotCapacity) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            RideId = rideId,
            DayOfWeek = dayOfWeek,
            StartTime = startTime,
            EndTime = endTime,
            SlotDurationMinutes = slotDurationMinutes,
            SlotCapacity = slotCapacity,
        };

    private static (
        SaleService Service,
        FakeSaleRepository Repository,
        Ride Ride,
        Guid EmployeeId) CreateFixture(DateTimeOffset utcNow)
    {
        ParkClock parkClock = new(
            new FixedTimeProvider(utcNow),
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        FakeSaleRepository repository = new() { AssignedRide = ride };
        return (new SaleService(repository, parkClock, new TicketCodeGenerator()), repository, ride,
            Guid.CreateVersion7());
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeSaleRepository : ISaleRepository
    {
        public Ride? AssignedRide { get; set; }

        public List<RideSchedule> Schedules { get; set; } = [];

        public Dictionary<TimeOnly, int> TicketCounts { get; } = [];

        public Task<Buyer?> FindBuyerAsync(
            Guid buyerId,
            CancellationToken cancellationToken) =>
            Task.FromResult<Buyer?>(null);

        public Task<List<Ride>> GetActiveAssignedRidesAsync(
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<List<Ride>>([]);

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

        public Task<Ride?> FindAssignedRideAsync(
            Guid rideId,
            Guid employeeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(AssignedRide);

        public Task<List<RideSchedule>> GetSchedulesAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Schedules);

        public Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
            Guid rideId,
            DateOnly usageDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(TicketCounts);

        public Task<Dictionary<SaleSlotKey, int>> CountActiveTicketsAsync(
            IReadOnlyCollection<SaleSlotKey> slots,
            CancellationToken cancellationToken) =>
            Task.FromResult(new Dictionary<SaleSlotKey, int>());

        public Task<IRideWriteLock> LockRidesAsync(
            IReadOnlyCollection<Guid> rideIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IRideWriteLock>(new FakeRideWriteLock());

        public Task AddAsync(Sale sale, CancellationToken cancellationToken) =>
            Task.CompletedTask;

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
