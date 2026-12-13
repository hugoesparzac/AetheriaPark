using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Rides;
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
        SaleService saleService = new(
            saleRepository,
            parkClock,
            new TicketCodeGenerator());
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

    [Fact]
    public async Task CreateSale_RejectsDateBeforeParkDateOrBeyondSevenDays()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));

        // Act
        Func<Task> beforeParkDateAct = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 6),
                new TimeOnly(12, 0)),
            CancellationToken.None);
        Func<Task> beyondSevenDaysAct = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 15),
                new TimeOnly(12, 0)),
            CancellationToken.None);
        Func<Task> seventhDayAct = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 14),
                new TimeOnly(12, 0)),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleDateWindowException>(beforeParkDateAct);
        _ = await Assert.ThrowsAsync<SaleDateWindowException>(beyondSevenDaysAct);
        Assert.Empty(saleRepository.AddedSales);
        await seventhDayAct();

        (SaleService boundarySaleService, FakeSaleRepository boundaryRepository,
            Buyer boundaryBuyer, Ride boundaryRide, Guid boundaryEmployeeId) =
            CreateSaleFixture(new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));
        SaleResponse response = await boundarySaleService.CreateSaleAsync(
            boundaryEmployeeId,
            CreateRequest(
                boundaryBuyer.Id,
                boundaryRide.Id,
                new DateOnly(2026, 12, 7),
                new TimeOnly(22, 0)),
            CancellationToken.None);
        Assert.NotNull(response);
        _ = Assert.Single(boundaryRepository.AddedSales);
    }

    [Fact]
    public async Task CreateSale_RejectsPastSlotOnCurrentParkDate()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));

        // Act
        Func<Task> pastSlotAct = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 7),
                new TimeOnly(11, 59)),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleSlotUnavailableException>(pastSlotAct);
        Assert.Empty(saleRepository.AddedSales);

        _ = await saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 7),
                new TimeOnly(12, 30)),
            CancellationToken.None);
        _ = await saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 8),
                new TimeOnly(8, 0)),
            CancellationToken.None);
        Assert.Equal(2, saleRepository.AddedSales.Count);
    }

    [Fact]
    public async Task CreateSale_RejectsTimeOutsideActiveScheduleDayOrUnalignedToSlot()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        var usageDate = new DateOnly(2026, 12, 8);
        saleRepository.Schedules =
        [
            CreateSchedule(
                ride.Id,
                null,
                new TimeOnly(10, 0),
                new TimeOnly(12, 0),
                slotDurationMinutes: 30,
                slotCapacity: 10),
        ];

        // Act
        Func<Task> outsideScheduleAct = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                usageDate,
                new TimeOnly(9, 0)),
            CancellationToken.None);
        Func<Task> unalignedSlotAct = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                usageDate,
                new TimeOnly(10, 15)),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleSlotUnavailableException>(outsideScheduleAct);
        _ = await Assert.ThrowsAsync<SaleSlotUnavailableException>(unalignedSlotAct);
        Assert.Empty(saleRepository.AddedSales);

        _ = await saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                usageDate,
                new TimeOnly(10, 30)),
            CancellationToken.None);
        _ = Assert.Single(saleRepository.AddedSales);

        short otherDay = (short)(((int)usageDate.DayOfWeek + 1) % 7);
        (SaleService otherDayService, FakeSaleRepository otherDayRepository,
            Buyer otherDayBuyer, Ride otherDayRide, Guid otherDayEmployeeId) =
            CreateSaleFixture(new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        otherDayRepository.Schedules =
        [
            CreateSchedule(
                otherDayRide.Id,
                otherDay,
                new TimeOnly(10, 0),
                new TimeOnly(12, 0),
                slotDurationMinutes: 30,
                slotCapacity: 10),
        ];
        Func<Task> wrongDayAct = () => otherDayService.CreateSaleAsync(
            otherDayEmployeeId,
            CreateRequest(
                otherDayBuyer.Id,
                otherDayRide.Id,
                usageDate,
                new TimeOnly(10, 30)),
            CancellationToken.None);
        _ = await Assert.ThrowsAsync<SaleSlotUnavailableException>(wrongDayAct);
        Assert.Empty(otherDayRepository.AddedSales);
    }

    [Fact]
    public async Task CreateSale_RejectsInactiveOrUnassignedRide()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        var usageDate = new DateOnly(2026, 12, 8);
        ride.IsActive = false;
        SaleRequest request = CreateRequest(
            buyer.Id,
            ride.Id,
            usageDate,
            new TimeOnly(10, 30));

        // Act
        Func<Task> inactiveRideAct = () => saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleRideUnavailableException>(inactiveRideAct);
        Assert.Empty(saleRepository.AddedSales);

        saleRepository.AssignedRide = null;
        Func<Task> unassignedRideAct = () => saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);
        _ = await Assert.ThrowsAsync<RideAccessDeniedException>(unassignedRideAct);
        Assert.Empty(saleRepository.AddedSales);
    }

    [Theory]
    [InlineData(2, 1, false)]
    [InlineData(2, 2, true)]
    [InlineData(0, 3, false)]
    [InlineData(0, 4, true)]
    public async Task CreateSale_CountsExistingAndSameSaleTicketsAgainstCapacity(
        int existingTickets,
        int requestedTickets,
        bool shouldReject)
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        var usageDate = new DateOnly(2026, 12, 8);
        var usageTime = new TimeOnly(10, 0);
        saleRepository.Schedules =
        [
            CreateSchedule(
                ride.Id,
                null,
                new TimeOnly(10, 0),
                new TimeOnly(12, 0),
                slotDurationMinutes: 30,
                slotCapacity: 3),
        ];
        saleRepository.ExistingTicketCounts[(ride.Id, usageDate, usageTime)] =
            existingTickets;
        SaleRequest request = new(
            buyer.Id,
            Enumerable.Range(0, requestedTickets)
                .Select(_ => new SaleTicketRequest(ride.Id, usageDate, usageTime))
                .ToList());

        // Act
        Func<Task> act = () => saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        if (shouldReject)
        {
            _ = await Assert.ThrowsAsync<SaleSlotUnavailableException>(act);
            Assert.Empty(saleRepository.AddedSales);
        }
        else
        {
            await act();
            Sale sale = Assert.Single(saleRepository.AddedSales);
            Assert.Equal(requestedTickets, sale.Tickets.Count);
        }
    }

    [Fact]
    public async Task CreateSale_RegeneratesTicketCodesAfterCollision()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        saleRepository.CollisionsToThrow = 1;
        SaleRequest request = new(
            buyer.Id,
            [
                new SaleTicketRequest(
                    ride.Id,
                    new DateOnly(2026, 12, 8),
                    new TimeOnly(10, 0)),
                new SaleTicketRequest(
                    ride.Id,
                    new DateOnly(2026, 12, 8),
                    new TimeOnly(10, 30)),
            ]);

        // Act
        SaleResponse response = await saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(2, saleRepository.SaveCalls);
        Assert.Equal(2, saleRepository.SavedCodesByAttempt.Count);
        Assert.Equal(
            saleRepository.SavedCodesByAttempt[1],
            response.Tickets.Select(ticket => ticket.TicketCode));
        Assert.NotEqual(
            saleRepository.SavedCodesByAttempt[0],
            saleRepository.SavedCodesByAttempt[1]);
    }

    [Fact]
    public async Task CreateSale_StopsRetryingAfterThreeCodeCollisions()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        saleRepository.CollisionsToThrow = 3;

        // Act
        Func<Task> act = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 8),
                new TimeOnly(10, 0)),
            CancellationToken.None);

        // Assert
        SaleTicketCodeConflictException exception =
            await Assert.ThrowsAsync<SaleTicketCodeConflictException>(act);
        _ = Assert.IsType<TicketCodeCollisionException>(exception.InnerException);
        Assert.Equal(3, saleRepository.SaveCalls);
    }

    [Fact]
    public async Task CreateSale_RejectsEmptyNullOrOversizedTicketLists()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        SaleTicketRequest ticket = new(
            ride.Id,
            new DateOnly(2026, 12, 8),
            new TimeOnly(10, 0));
        SaleRequest emptyRequest = new(buyer.Id, []);
        SaleRequest nullRequest = new(buyer.Id, null!);
        SaleRequest oversizedRequest = new(
            buyer.Id,
            Enumerable
                .Range(0, SaleRequestValidator.MaxTicketsPerSale + 1)
                .Select(_ => ticket)
                .ToList());

        // Act
        Func<Task> emptyAct = () => saleService.CreateSaleAsync(
            employeeId,
            emptyRequest,
            CancellationToken.None);
        Func<Task> nullAct = () => saleService.CreateSaleAsync(
            employeeId,
            nullRequest,
            CancellationToken.None);
        Func<Task> oversizedAct = () => saleService.CreateSaleAsync(
            employeeId,
            oversizedRequest,
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleTicketCountException>(emptyAct);
        _ = await Assert.ThrowsAsync<SaleTicketCountException>(nullAct);
        _ = await Assert.ThrowsAsync<SaleTicketCountException>(oversizedAct);
        Assert.Equal(0, saleRepository.LockCalls);
        Assert.Empty(saleRepository.AddedSales);
    }

    [Fact]
    public async Task CreateSale_RechecksBuyerUnderLock()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        saleRepository.BuyerLookupLimit = 1;

        // Act
        Func<Task> act = () => saleService.CreateSaleAsync(
            employeeId,
            CreateRequest(
                buyer.Id,
                ride.Id,
                new DateOnly(2026, 12, 8),
                new TimeOnly(10, 0)),
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<BuyerNotFoundException>(act);
        Assert.Equal(1, saleRepository.LockCalls);
        Assert.Empty(saleRepository.AddedSales);
    }

    [Fact]
    public async Task CreateSale_ValidatesBuyerAndRideAccessBeforeLocking()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        SaleRequest request = CreateRequest(
            buyer.Id,
            ride.Id,
            new DateOnly(2026, 12, 8),
            new TimeOnly(10, 0));

        // Act: missing buyer
        saleRepository.Buyer = null;
        Func<Task> missingBuyerAct = () => saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<BuyerNotFoundException>(missingBuyerAct);
        Assert.Equal(0, saleRepository.LockCalls);

        // Act: unassigned ride
        saleRepository.Buyer = buyer;
        saleRepository.AssignedRide = null;
        Func<Task> unassignedRideAct = () => saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<RideAccessDeniedException>(unassignedRideAct);
        Assert.Equal(0, saleRepository.LockCalls);

        // Act: inactive ride
        saleRepository.AssignedRide = ride;
        ride.IsActive = false;
        Func<Task> inactiveRideAct = () => saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<SaleRideUnavailableException>(inactiveRideAct);
        Assert.Equal(0, saleRepository.LockCalls);
    }

    [Fact]
    public async Task CreateSale_ChecksCapacityForAllSlotsInOneQuery()
    {
        // Arrange
        (SaleService saleService, FakeSaleRepository saleRepository, Buyer buyer, Ride ride,
            Guid employeeId) = CreateSaleFixture(
                new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero));
        var usageDate = new DateOnly(2026, 12, 8);
        saleRepository.Schedules =
        [
            CreateSchedule(
                ride.Id,
                null,
                new TimeOnly(10, 0),
                new TimeOnly(12, 0),
                slotDurationMinutes: 30,
                slotCapacity: 5),
        ];
        saleRepository.ExistingTicketCounts[(ride.Id, usageDate, new TimeOnly(10, 0))] = 1;
        SaleRequest request = new(
            buyer.Id,
            [
                new SaleTicketRequest(ride.Id, usageDate, new TimeOnly(10, 0)),
                new SaleTicketRequest(ride.Id, usageDate, new TimeOnly(10, 30)),
                new SaleTicketRequest(ride.Id, usageDate, new TimeOnly(10, 0)),
            ]);

        // Act
        SaleResponse response = await saleService.CreateSaleAsync(
            employeeId,
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(3, response.Tickets.Count);
        Assert.Equal(1, saleRepository.CountCalls);
        Assert.Equal(2, saleRepository.LastRequestedSlots.Count);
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
        Buyer Buyer,
        Ride Ride,
        Guid EmployeeId) CreateSaleFixture(DateTimeOffset utcNow)
    {
        ParkClock parkClock = new(
            new FixedTimeProvider(utcNow),
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-WINDOW-001",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        FakeSaleRepository repository = new()
        {
            Buyer = buyer,
            AssignedRide = ride,
        };
        return (new SaleService(repository, parkClock, new TicketCodeGenerator()), repository, buyer, ride,
            Guid.CreateVersion7());
    }

    private static SaleRequest CreateRequest(
        Guid buyerId,
        Guid rideId,
        DateOnly usageDate,
        TimeOnly usageTime) =>
        new(
            buyerId,
            [new SaleTicketRequest(rideId, usageDate, usageTime)]);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeSaleRepository : ISaleRepository
    {
        public Buyer? Buyer { get; set; }

        public Ride? AssignedRide { get; set; }

        public int LockCalls { get; private set; }

        public int CollisionsToThrow { get; set; }

        public int BuyerLookupLimit { get; set; } = int.MaxValue;

        private int _buyerLookups;

        public int SaveCalls { get; private set; }

        public List<List<string>> SavedCodesByAttempt { get; } = [];

        public List<Sale> AddedSales { get; } = [];

        public List<RideSchedule>? Schedules { get; set; }

        public Dictionary<(Guid RideId, DateOnly UsageDate, TimeOnly UsageTime), int>
            ExistingTicketCounts
        { get; } = [];

        public Task<Buyer?> FindBuyerAsync(
            Guid buyerId,
            CancellationToken cancellationToken)
        {
            _buyerLookups++;
            return Task.FromResult(_buyerLookups > BuyerLookupLimit ? null : Buyer);
        }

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
            Task.FromResult(Schedules ?? CreateDefaultSchedule(rideId));

        private static List<RideSchedule> CreateDefaultSchedule(Guid rideId) =>
        [
            CreateSchedule(
                rideId,
                null,
                new TimeOnly(8, 0),
                new TimeOnly(23, 0),
                slotDurationMinutes: 30,
                slotCapacity: 100),
        ];

        public Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
            Guid rideId,
            DateOnly usageDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(new Dictionary<TimeOnly, int>());

        public int CountCalls { get; private set; }

        public IReadOnlyCollection<SaleSlotKey> LastRequestedSlots { get; private set; } = [];

        public Task<Dictionary<SaleSlotKey, int>> CountActiveTicketsAsync(
            IReadOnlyCollection<SaleSlotKey> slots,
            CancellationToken cancellationToken)
        {
            CountCalls++;
            LastRequestedSlots = slots;
            Dictionary<SaleSlotKey, int> counts = [];
            foreach (SaleSlotKey slot in slots)
            {
                counts[slot] = ExistingTicketCounts.GetValueOrDefault(
                    (slot.RideId, slot.UsageDate, slot.UsageTime));
            }

            return Task.FromResult(counts);
        }

        public Task<IRideWriteLock> LockRidesAsync(
            IReadOnlyCollection<Guid> rideIds,
            CancellationToken cancellationToken)
        {
            LockCalls++;
            return Task.FromResult<IRideWriteLock>(new FakeRideWriteLock());
        }

        public Task AddAsync(Sale sale, CancellationToken cancellationToken)
        {
            AddedSales.Add(sale);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCalls++;
            SavedCodesByAttempt.Add(
                AddedSales
                    .SelectMany(sale => sale.Tickets)
                    .Select(ticket => ticket.TicketCode)
                    .ToList());
            if (CollisionsToThrow > 0)
            {
                CollisionsToThrow--;
                throw new TicketCodeCollisionException(
                    "A ticket code collided with an existing ticket.");
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FakeRideWriteLock : IRideWriteLock
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
