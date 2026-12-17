using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Reports;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Reports;

[Collection(PostgreSqlCollection.Name)]
public sealed class ReportPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly DbContextOptions<AetheriaParkDbContext> _options =
        new DbContextOptionsBuilder<AetheriaParkDbContext>()
            .UseNpgsql(fixture.ConnectionString)
            .Options;

    public async ValueTask InitializeAsync()
    {
        await using AetheriaParkDbContext db = new(_options);
        _ = await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CountDailyTicketsAsync_UsesInclusiveStartAndExclusiveEnd()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-001",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-001",
            Email = "grace.report@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        (Sale Sale, Ticket Ticket) beforeStart = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 7, 5, 59, 59, TimeSpan.Zero),
            "AP-REPORT-0000000001");
        (Sale Sale, Ticket Ticket) atStart = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            "AP-REPORT-0000000002");
        (Sale Sale, Ticket Ticket) beforeEnd = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 8, 5, 59, 59, TimeSpan.Zero),
            "AP-REPORT-0000000003");
        (Sale Sale, Ticket Ticket) atEnd = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            "AP-REPORT-0000000004");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(beforeStart.Sale, atStart.Sale, beforeEnd.Sale, atEnd.Sale);
            seed.Tickets.AddRange(
                beforeStart.Ticket,
                atStart.Ticket,
                beforeEnd.Ticket,
                atEnd.Ticket);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        int count = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            rideId: null,
            CancellationToken.None);

        // Assert
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task CountDailyTicketsAsync_CountsTicketsRegardlessOfUsageStateAndReturnsZero()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-002",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-002",
            Email = "grace.usage@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var saleId = Guid.CreateVersion7();
        DateTimeOffset saleDate = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = 75.75m,
        };
        Ticket futureUsage = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000005",
            new DateOnly(2026, 12, 14),
            new TimeOnly(10, 0));
        Ticket pastUsageCheckedIn = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000006",
            new DateOnly(2026, 12, 1),
            new TimeOnly(12, 0),
            checkedInAt: new DateTimeOffset(2026, 12, 1, 17, 0, 0, TimeSpan.Zero),
            checkedInByEmployeeId: operatorEmployee.Id);
        Ticket rescheduled = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000007",
            new DateOnly(2026, 12, 9),
            new TimeOnly(11, 0),
            rescheduleCount: 1);
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(futureUsage, pastUsageCheckedIn, rescheduled);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        int soldCount = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            rideId: null,
            CancellationToken.None);
        int emptyDayCount = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 9, 6, 0, 0, TimeSpan.Zero),
            rideId: null,
            CancellationToken.None);

        // Assert
        Assert.Equal(3, soldCount);
        Assert.Equal(0, emptyDayCount);
    }

    [Fact]
    public async Task CountDailyTicketsAsync_ExcludesCanceledTicketsAndCanceledSales()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-003",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-003",
            Email = "grace.canceled@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tobogán",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        DateTimeOffset saleDate = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
        var activeSaleId = Guid.CreateVersion7();
        Sale activeSale = new()
        {
            Id = activeSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = 50.50m,
        };
        Ticket kept = CreateTicket(
            activeSaleId,
            ride.Id,
            "AP-REPORT-0000000008",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        Ticket canceledTicket = CreateTicket(
            activeSaleId,
            ride.Id,
            "AP-REPORT-0000000009",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        canceledTicket.DeletedAt = new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero);
        var canceledSaleId = Guid.CreateVersion7();
        Sale canceledSale = new()
        {
            Id = canceledSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = 25.25m,
            DeletedAt = new DateTimeOffset(2026, 12, 7, 22, 0, 0, TimeSpan.Zero),
        };
        Ticket ticketInCanceledSale = CreateTicket(
            canceledSaleId,
            ride.Id,
            "AP-REPORT-0000000010",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(activeSale, canceledSale);
            seed.Tickets.AddRange(kept, canceledTicket, ticketInCanceledSale);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        int count = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            rideId: null,
            CancellationToken.None);

        // Assert
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task CountDailyTicketsAsync_PreservesSoftDeletedBuyerOperatorAndRideHistory()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-004",
            DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero),
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-004",
            Email = "grace.history@aetheria.park",
            Role = EmployeeRole.RideOperator,
            DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero),
        };
        Ride removedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 25.25m,
            IsActive = true,
            DeletedAt = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero),
        };
        Ride deactivatedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = false,
        };
        var saleId = Guid.CreateVersion7();
        DateTimeOffset saleDate = new(2026, 12, 7, 19, 0, 0, TimeSpan.Zero);
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = 50.50m,
        };
        Ticket removedRideTicket = CreateTicket(
            saleId,
            removedRide.Id,
            "AP-REPORT-0000000011",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        Ticket deactivatedRideTicket = CreateTicket(
            saleId,
            deactivatedRide.Id,
            "AP-REPORT-0000000012",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            seed.Rides.AddRange(removedRide, deactivatedRide);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(removedRideTicket, deactivatedRideTicket);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        int allRidesCount = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            rideId: null,
            CancellationToken.None);
        int removedRideCount = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            removedRide.Id,
            CancellationToken.None);
        int deactivatedRideCount = await repository.CountDailyTicketsAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            deactivatedRide.Id,
            CancellationToken.None);

        // Assert
        Assert.Equal(2, allRidesCount);
        Assert.Equal(1, removedRideCount);
        Assert.Equal(1, deactivatedRideCount);
    }

    [Fact]
    public async Task GetRevenueAsync_UsesInclusiveStartAndExclusiveEnd()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-005",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-005",
            Email = "grace.boundaries@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        (Sale BeforeStart, Sale AtStart, Sale BeforeEnd, Sale AtEnd) sales = (
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 7, 5, 59, 59, TimeSpan.Zero),
                10.00m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
                20.00m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 8, 5, 59, 59, TimeSpan.Zero),
                30.00m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
                40.00m));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            seed.Sales.AddRange(
                sales.BeforeStart,
                sales.AtStart,
                sales.BeforeEnd,
                sales.AtEnd);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportRevenueRow revenue = await repository.GetRevenueAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);
        ReportRevenueRow offsetRevenue = await repository.GetRevenueAsync(
            new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.FromHours(-6)),
            new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.FromHours(-6)),
            CancellationToken.None);

        // Assert
        Assert.Equal(50.00m, revenue.NetAmount);
        Assert.Equal(2, revenue.SaleCount);
        Assert.Equal(50.00m, offsetRevenue.NetAmount);
        Assert.Equal(2, offsetRevenue.SaleCount);
    }

    [Fact]
    public async Task GetRevenueAsync_ExcludesCanceledTicketsAndCanceledSales()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-006",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-006",
            Email = "grace.revenue@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        DateTimeOffset saleDate = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
        var activeSaleId = Guid.CreateVersion7();
        Sale activeSale = new()
        {
            Id = activeSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = 25.25m,
        };
        Ticket kept = CreateTicket(
            activeSaleId,
            ride.Id,
            "AP-REPORT-0000000013",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        Ticket canceledTicket = CreateTicket(
            activeSaleId,
            ride.Id,
            "AP-REPORT-0000000014",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        canceledTicket.DeletedAt = new DateTimeOffset(2026, 12, 7, 21, 0, 0, TimeSpan.Zero);
        var canceledSaleId = Guid.CreateVersion7();
        Sale canceledSale = new()
        {
            Id = canceledSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = 50.50m,
            DeletedAt = new DateTimeOffset(2026, 12, 7, 22, 0, 0, TimeSpan.Zero),
        };
        Ticket ticketInCanceledSale = CreateTicket(
            canceledSaleId,
            ride.Id,
            "AP-REPORT-0000000015",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(activeSale, canceledSale);
            seed.Tickets.AddRange(kept, canceledTicket, ticketInCanceledSale);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportRevenueRow revenue = await repository.GetRevenueAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.Equal(25.25m, revenue.NetAmount);
        Assert.Equal(1, revenue.SaleCount);
    }

    [Fact]
    public async Task GetRevenueAsync_PreservesPriceSnapshotsAfterRidePriceEditsAndSoftDeletedEntities()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-007",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-007",
            Email = "grace.snapshot@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 20.00m,
            IsActive = true,
        };
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 40.00m,
        };
        Ticket rescheduledTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000016",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0),
            rescheduleCount: 1);
        rescheduledTicket.UnitPrice = 20.00m;
        Ticket checkedInTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000017",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30),
            checkedInAt: new DateTimeOffset(2026, 12, 8, 17, 0, 0, TimeSpan.Zero),
            checkedInByEmployeeId: operatorEmployee.Id);
        checkedInTicket.UnitPrice = 20.00m;
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(rescheduledTicket, checkedInTicket);
            _ = await seed.SaveChangesAsync();
        }

        await using (AetheriaParkDbContext mutate = new(_options))
        {
            Ride storedRide = await mutate.Rides.SingleAsync(stored => stored.Id == ride.Id);
            storedRide.TicketPrice = 99.00m;
            storedRide.IsActive = false;
            storedRide.DeletedAt = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
            Buyer storedBuyer = await mutate.Buyers.SingleAsync(stored => stored.Id == buyer.Id);
            storedBuyer.DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
            Employee storedEmployee = await mutate.Employees.SingleAsync(
                stored => stored.Id == operatorEmployee.Id);
            storedEmployee.DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero);
            _ = await mutate.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportRevenueRow revenue = await repository.GetRevenueAsync(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.Equal(40.00m, revenue.NetAmount);
        Assert.Equal(1, revenue.SaleCount);
    }

    [Fact]
    public async Task GetTopBuyerAsync_UsesParkTimezoneMonthBoundaries()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-101",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-101",
            Email = "grace.buyer.boundary@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        (Sale Sale, Ticket Ticket) beforeStart = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 1, 5, 59, 59, TimeSpan.Zero),
            "AP-REPORT-0000000101");
        (Sale Sale, Ticket Ticket) atStart = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
            "AP-REPORT-0000000102");
        (Sale Sale, Ticket Ticket) beforeEnd = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2026, 12, 31, 5, 59, 59, TimeSpan.Zero),
            "AP-REPORT-0000000103");
        (Sale Sale, Ticket Ticket) atEnd = CreateSale(
            buyer.Id,
            operatorEmployee.Id,
            ride.Id,
            new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
            "AP-REPORT-0000000104");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(beforeStart.Sale, atStart.Sale, beforeEnd.Sale, atEnd.Sale);
            seed.Tickets.AddRange(
                beforeStart.Ticket,
                atStart.Ticket,
                beforeEnd.Ticket,
                atEnd.Ticket);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopBuyerRow? topBuyer = await repository.GetTopBuyerAsync(
            new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topBuyer);
        Assert.Equal(buyer.Id, topBuyer.BuyerId);
        Assert.Equal(2, topBuyer.TicketCount);
        Assert.Equal(50.50m, topBuyer.NetAmount);
    }

    [Fact]
    public async Task GetTopBuyerAsync_ExcludesCanceledTicketsAndCanceledSales()
    {
        // Arrange
        Buyer ada = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-102",
        };
        Buyer grace = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "BUY-REPORT-103",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Alan",
            LastName = "Turing",
            DocumentNumber = "EMP-REPORT-102",
            Email = "alan.buyer.cancel@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var adaSaleId = Guid.CreateVersion7();
        Sale adaSale = new()
        {
            Id = adaSaleId,
            BuyerId = ada.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 75.75m,
        };
        Ticket adaTicket1 = CreateTicket(
            adaSaleId,
            ride.Id,
            "AP-REPORT-0000000105",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        Ticket adaTicket2 = CreateTicket(
            adaSaleId,
            ride.Id,
            "AP-REPORT-0000000106",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        Ticket adaTicket3 = CreateTicket(
            adaSaleId,
            ride.Id,
            "AP-REPORT-0000000107",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        var adaPartialSaleId = Guid.CreateVersion7();
        Sale adaPartialSale = new()
        {
            Id = adaPartialSaleId,
            BuyerId = ada.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        Ticket adaKept = CreateTicket(
            adaPartialSaleId,
            ride.Id,
            "AP-REPORT-0000000108",
            new DateOnly(2026, 12, 11),
            new TimeOnly(10, 0));
        Ticket adaCanceled = CreateTicket(
            adaPartialSaleId,
            ride.Id,
            "AP-REPORT-0000000109",
            new DateOnly(2026, 12, 11),
            new TimeOnly(10, 30));
        adaCanceled.DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
        var graceSaleId = Guid.CreateVersion7();
        Sale graceCanceledSale = new()
        {
            Id = graceSaleId,
            BuyerId = grace.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 126.25m,
            DeletedAt = new DateTimeOffset(2026, 12, 9, 19, 0, 0, TimeSpan.Zero),
        };
        Ticket graceTicket1 = CreateTicket(
            graceSaleId,
            ride.Id,
            "AP-REPORT-0000000110",
            new DateOnly(2026, 12, 12),
            new TimeOnly(10, 0));
        Ticket graceTicket2 = CreateTicket(
            graceSaleId,
            ride.Id,
            "AP-REPORT-0000000111",
            new DateOnly(2026, 12, 12),
            new TimeOnly(10, 30));
        Ticket graceTicket3 = CreateTicket(
            graceSaleId,
            ride.Id,
            "AP-REPORT-0000000112",
            new DateOnly(2026, 12, 12),
            new TimeOnly(11, 0));
        Ticket graceTicket4 = CreateTicket(
            graceSaleId,
            ride.Id,
            "AP-REPORT-0000000113",
            new DateOnly(2026, 12, 12),
            new TimeOnly(11, 30));
        Ticket graceTicket5 = CreateTicket(
            graceSaleId,
            ride.Id,
            "AP-REPORT-0000000114",
            new DateOnly(2026, 12, 12),
            new TimeOnly(12, 0));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(ada);
            _ = seed.Buyers.Add(grace);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(adaSale, adaPartialSale, graceCanceledSale);
            seed.Tickets.AddRange(
                adaTicket1,
                adaTicket2,
                adaTicket3,
                adaKept,
                adaCanceled,
                graceTicket1,
                graceTicket2,
                graceTicket3,
                graceTicket4,
                graceTicket5);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopBuyerRow? topBuyer = await repository.GetTopBuyerAsync(
            new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topBuyer);
        Assert.Equal(ada.Id, topBuyer.BuyerId);
        Assert.Equal(4, topBuyer.TicketCount);
        Assert.Equal(101.00m, topBuyer.NetAmount);
    }

    [Fact]
    public async Task GetTopBuyerAsync_PreservesRemovedBuyerHistoryAndPriceSnapshots()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-104",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-103",
            Email = "grace.buyer.snapshot@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 20.00m,
            IsActive = true,
        };
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 40.00m,
        };
        Ticket rescheduledTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000115",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0),
            rescheduleCount: 1);
        rescheduledTicket.UnitPrice = 20.00m;
        Ticket checkedInTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-REPORT-0000000116",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30),
            checkedInAt: new DateTimeOffset(2026, 12, 8, 17, 0, 0, TimeSpan.Zero),
            checkedInByEmployeeId: operatorEmployee.Id);
        checkedInTicket.UnitPrice = 20.00m;
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(rescheduledTicket, checkedInTicket);
            _ = await seed.SaveChangesAsync();
        }

        await using (AetheriaParkDbContext mutate = new(_options))
        {
            Ride storedRide = await mutate.Rides.SingleAsync(stored => stored.Id == ride.Id);
            storedRide.TicketPrice = 99.00m;
            Buyer storedBuyer = await mutate.Buyers.SingleAsync(stored => stored.Id == buyer.Id);
            storedBuyer.DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
            _ = await mutate.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopBuyerRow? topBuyer = await repository.GetTopBuyerAsync(
            new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topBuyer);
        Assert.Equal(buyer.Id, topBuyer.BuyerId);
        Assert.Equal("Ada", topBuyer.FirstName);
        Assert.Equal("BUY-REPORT-104", topBuyer.DocumentNumber);
        Assert.Equal(2, topBuyer.TicketCount);
        Assert.Equal(40.00m, topBuyer.NetAmount);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero),
            topBuyer.DeletedAt);
    }

    [Fact]
    public async Task GetTopBuyerAsync_BreaksTiesByNetAmountThenAlphabetically()
    {
        // Arrange
        Buyer aaron = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Aaron",
            LastName = "Aaronson",
            DocumentNumber = "BUY-REPORT-105",
        };
        Buyer zara = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Zara",
            LastName = "Adams",
            DocumentNumber = "BUY-REPORT-106",
        };
        Buyer amy = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Amy",
            LastName = "Young",
            DocumentNumber = "BUY-REPORT-107",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-104",
            Email = "grace.buyer.ties@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var aaronSaleId = Guid.CreateVersion7();
        Sale aaronSale = new()
        {
            Id = aaronSaleId,
            BuyerId = aaron.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
        };
        Ticket aaronTicket1 = CreateTicket(
            aaronSaleId,
            ride.Id,
            "AP-REPORT-0000000117",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        Ticket aaronTicket2 = CreateTicket(
            aaronSaleId,
            ride.Id,
            "AP-REPORT-0000000118",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        var zaraSaleId = Guid.CreateVersion7();
        Sale zaraSale = new()
        {
            Id = zaraSaleId,
            BuyerId = zara.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 100.00m,
        };
        Ticket zaraTicket1 = CreateTicket(
            zaraSaleId,
            ride.Id,
            "AP-REPORT-0000000119",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        zaraTicket1.UnitPrice = 50.00m;
        Ticket zaraTicket2 = CreateTicket(
            zaraSaleId,
            ride.Id,
            "AP-REPORT-0000000120",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 30));
        zaraTicket2.UnitPrice = 50.00m;
        var amySaleId = Guid.CreateVersion7();
        Sale amySale = new()
        {
            Id = amySaleId,
            BuyerId = amy.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 20, 0, 0, TimeSpan.Zero),
            TotalAmount = 100.00m,
        };
        Ticket amyTicket1 = CreateTicket(
            amySaleId,
            ride.Id,
            "AP-REPORT-0000000121",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 0));
        amyTicket1.UnitPrice = 50.00m;
        Ticket amyTicket2 = CreateTicket(
            amySaleId,
            ride.Id,
            "AP-REPORT-0000000122",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 30));
        amyTicket2.UnitPrice = 50.00m;
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(aaron);
            _ = seed.Buyers.Add(zara);
            _ = seed.Buyers.Add(amy);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(aaronSale, zaraSale, amySale);
            seed.Tickets.AddRange(
                aaronTicket1,
                aaronTicket2,
                zaraTicket1,
                zaraTicket2,
                amyTicket1,
                amyTicket2);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopBuyerRow? topBuyer = await repository.GetTopBuyerAsync(
            new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topBuyer);
        Assert.Equal(zara.Id, topBuyer.BuyerId);
        Assert.Equal("Zara", topBuyer.FirstName);
        Assert.Equal("Adams", topBuyer.LastName);
        Assert.Equal(2, topBuyer.TicketCount);
        Assert.Equal(100.00m, topBuyer.NetAmount);
    }

    [Fact]
    public async Task GetTopBuyerAsync_OrdersByTicketCountBeforeNetAmount()
    {
        // Arrange
        Buyer bea = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Bea",
            LastName = "Buys",
            DocumentNumber = "BUY-REPORT-111",
        };
        Buyer nick = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Nick",
            LastName = "Net",
            DocumentNumber = "BUY-REPORT-112",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-108",
            Email = "grace.buyer.count@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10.00m,
            IsActive = true,
        };
        var beaSaleId = Guid.CreateVersion7();
        Sale beaSale = new()
        {
            Id = beaSaleId,
            BuyerId = bea.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 30.00m,
        };
        Ticket beaTicket1 = CreateTicket(
            beaSaleId,
            ride.Id,
            "AP-REPORT-0000000160",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        beaTicket1.UnitPrice = 10.00m;
        Ticket beaTicket2 = CreateTicket(
            beaSaleId,
            ride.Id,
            "AP-REPORT-0000000161",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        beaTicket2.UnitPrice = 10.00m;
        Ticket beaTicket3 = CreateTicket(
            beaSaleId,
            ride.Id,
            "AP-REPORT-0000000162",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        beaTicket3.UnitPrice = 10.00m;
        var nickSaleId = Guid.CreateVersion7();
        Sale nickSale = new()
        {
            Id = nickSaleId,
            BuyerId = nick.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 40.00m,
        };
        Ticket nickTicket1 = CreateTicket(
            nickSaleId,
            ride.Id,
            "AP-REPORT-0000000163",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 0));
        nickTicket1.UnitPrice = 20.00m;
        Ticket nickTicket2 = CreateTicket(
            nickSaleId,
            ride.Id,
            "AP-REPORT-0000000164",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 30));
        nickTicket2.UnitPrice = 20.00m;
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(bea);
            _ = seed.Buyers.Add(nick);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.Sales.AddRange(beaSale, nickSale);
            seed.Tickets.AddRange(
                beaTicket1,
                beaTicket2,
                beaTicket3,
                nickTicket1,
                nickTicket2);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopBuyerRow? topBuyer = await repository.GetTopBuyerAsync(
            new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topBuyer);
        Assert.Equal(bea.Id, topBuyer.BuyerId);
        Assert.Equal(3, topBuyer.TicketCount);
        Assert.Equal(30.00m, topBuyer.NetAmount);
    }

    [Fact]
    public async Task GetTopSellingRideAsync_CountsNonCanceledTicketsUpToCutoff()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-108",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-105",
            Email = "grace.ride.cutoff@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride carrusel = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride rueda = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var carruselSaleId = Guid.CreateVersion7();
        Sale carruselSale = new()
        {
            Id = carruselSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 75.75m,
        };
        Ticket carruselTicket1 = CreateTicket(
            carruselSaleId,
            carrusel.Id,
            "AP-REPORT-0000000123",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        Ticket carruselTicket2 = CreateTicket(
            carruselSaleId,
            carrusel.Id,
            "AP-REPORT-0000000124",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        Ticket carruselTicket3 = CreateTicket(
            carruselSaleId,
            carrusel.Id,
            "AP-REPORT-0000000125",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        Ticket carruselCanceled = CreateTicket(
            carruselSaleId,
            carrusel.Id,
            "AP-REPORT-0000000126",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 30));
        carruselCanceled.DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
        var carruselCanceledSaleId = Guid.CreateVersion7();
        Sale carruselCanceledSale = new()
        {
            Id = carruselCanceledSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
            DeletedAt = new DateTimeOffset(2026, 12, 8, 11, 0, 0, TimeSpan.Zero),
        };
        Ticket canceledSaleTicket1 = CreateTicket(
            carruselCanceledSaleId,
            carrusel.Id,
            "AP-REPORT-0000000127",
            new DateOnly(2026, 12, 11),
            new TimeOnly(10, 0));
        Ticket canceledSaleTicket2 = CreateTicket(
            carruselCanceledSaleId,
            carrusel.Id,
            "AP-REPORT-0000000128",
            new DateOnly(2026, 12, 11),
            new TimeOnly(10, 30));
        var ruedaSaleId = Guid.CreateVersion7();
        Sale ruedaSale = new()
        {
            Id = ruedaSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        Ticket ruedaTicket = CreateTicket(
            ruedaSaleId,
            rueda.Id,
            "AP-REPORT-0000000129",
            new DateOnly(2026, 12, 12),
            new TimeOnly(10, 0));
        var ruedaAtCutoffSaleId = Guid.CreateVersion7();
        Sale ruedaAtCutoffSale = new()
        {
            Id = ruedaAtCutoffSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero),
            TotalAmount = 75.75m,
        };
        Ticket ruedaAtCutoffTicket = CreateTicket(
            ruedaAtCutoffSaleId,
            rueda.Id,
            "AP-REPORT-0000000130",
            new DateOnly(2026, 12, 17),
            new TimeOnly(10, 0));
        Ticket ruedaAtCutoffTicket2 = CreateTicket(
            ruedaAtCutoffSaleId,
            rueda.Id,
            "AP-REPORT-0000000165",
            new DateOnly(2026, 12, 17),
            new TimeOnly(10, 30));
        Ticket ruedaAtCutoffTicket3 = CreateTicket(
            ruedaAtCutoffSaleId,
            rueda.Id,
            "AP-REPORT-0000000166",
            new DateOnly(2026, 12, 17),
            new TimeOnly(11, 0));
        var ruedaFutureSaleId = Guid.CreateVersion7();
        Sale ruedaFutureSale = new()
        {
            Id = ruedaFutureSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 16, 3, 30, 1, TimeSpan.Zero),
            TotalAmount = 101.00m,
        };
        Ticket ruedaFutureTicket1 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-0000000131",
            new DateOnly(2026, 12, 18),
            new TimeOnly(10, 0));
        Ticket ruedaFutureTicket2 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-0000000132",
            new DateOnly(2026, 12, 18),
            new TimeOnly(10, 30));
        Ticket ruedaFutureTicket3 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-0000000133",
            new DateOnly(2026, 12, 18),
            new TimeOnly(11, 0));
        Ticket ruedaFutureTicket4 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-0000000134",
            new DateOnly(2026, 12, 18),
            new TimeOnly(11, 30));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(carrusel);
            _ = seed.Rides.Add(rueda);
            seed.Sales.AddRange(
                carruselSale,
                carruselCanceledSale,
                ruedaSale,
                ruedaAtCutoffSale,
                ruedaFutureSale);
            seed.Tickets.AddRange(
                carruselTicket1,
                carruselTicket2,
                carruselTicket3,
                carruselCanceled,
                canceledSaleTicket1,
                canceledSaleTicket2,
                ruedaTicket,
                ruedaAtCutoffTicket,
                ruedaAtCutoffTicket2,
                ruedaAtCutoffTicket3,
                ruedaFutureTicket1,
                ruedaFutureTicket2,
                ruedaFutureTicket3,
                ruedaFutureTicket4);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopRideRow? topRide = await repository.GetTopSellingRideAsync(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topRide);
        Assert.Equal(rueda.Id, topRide.RideId);
        Assert.Equal(4, topRide.TicketCount);
        Assert.Equal(101.00m, topRide.NetAmount);
    }

    [Fact]
    public async Task GetTopSellingRideAsync_PreservesDeactivatedAndRemovedRideHistoryWithPriceSnapshots()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-109",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-106",
            Email = "grace.ride.snapshot@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride splash = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 20.00m,
            IsActive = true,
        };
        Ride rueda = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var splashSaleId = Guid.CreateVersion7();
        Sale splashSale = new()
        {
            Id = splashSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 40.00m,
        };
        Ticket splashTicket1 = CreateTicket(
            splashSaleId,
            splash.Id,
            "AP-REPORT-0000000135",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        splashTicket1.UnitPrice = 20.00m;
        Ticket splashTicket2 = CreateTicket(
            splashSaleId,
            splash.Id,
            "AP-REPORT-0000000136",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30),
            rescheduleCount: 1);
        splashTicket2.UnitPrice = 20.00m;
        var ruedaSaleId = Guid.CreateVersion7();
        Sale ruedaSale = new()
        {
            Id = ruedaSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        Ticket ruedaTicket = CreateTicket(
            ruedaSaleId,
            rueda.Id,
            "AP-REPORT-0000000137",
            new DateOnly(2026, 12, 11),
            new TimeOnly(10, 0));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(splash);
            _ = seed.Rides.Add(rueda);
            seed.Sales.AddRange(splashSale, ruedaSale);
            seed.Tickets.AddRange(splashTicket1, splashTicket2, ruedaTicket);
            _ = await seed.SaveChangesAsync();
        }

        await using (AetheriaParkDbContext mutate = new(_options))
        {
            Ride storedRide = await mutate.Rides.SingleAsync(stored => stored.Id == splash.Id);
            storedRide.TicketPrice = 99.00m;
            storedRide.IsActive = false;
            storedRide.DeletedAt = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);
            _ = await mutate.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopRideRow? topRide = await repository.GetTopSellingRideAsync(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topRide);
        Assert.Equal(splash.Id, topRide.RideId);
        Assert.Equal("Splash", topRide.Name);
        Assert.Equal(2, topRide.TicketCount);
        Assert.Equal(40.00m, topRide.NetAmount);
        Assert.False(topRide.IsActive);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero),
            topRide.DeletedAt);
    }

    [Fact]
    public async Task GetTopSellingRideAsync_BreaksTiesByNetRevenueThenAlphabetically()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-110",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-107",
            Email = "grace.ride.ties@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride alpha = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Alpha",
            TicketPrice = 20.20m,
            IsActive = true,
        };
        Ride zulu = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Zulu",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride xanadu = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Xanadu",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var alphaSaleId = Guid.CreateVersion7();
        Sale alphaSale = new()
        {
            Id = alphaSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 40.40m,
        };
        Ticket alphaTicket1 = CreateTicket(
            alphaSaleId,
            alpha.Id,
            "AP-REPORT-0000000138",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        alphaTicket1.UnitPrice = 20.20m;
        Ticket alphaTicket2 = CreateTicket(
            alphaSaleId,
            alpha.Id,
            "AP-REPORT-0000000139",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        alphaTicket2.UnitPrice = 20.20m;
        var zuluSaleId = Guid.CreateVersion7();
        Sale zuluSale = new()
        {
            Id = zuluSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
        };
        Ticket zuluTicket1 = CreateTicket(
            zuluSaleId,
            zulu.Id,
            "AP-REPORT-0000000140",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        Ticket zuluTicket2 = CreateTicket(
            zuluSaleId,
            zulu.Id,
            "AP-REPORT-0000000141",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 30));
        var xanaduSaleId = Guid.CreateVersion7();
        Sale xanaduSale = new()
        {
            Id = xanaduSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 20, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
        };
        Ticket xanaduTicket1 = CreateTicket(
            xanaduSaleId,
            xanadu.Id,
            "AP-REPORT-0000000142",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 0));
        Ticket xanaduTicket2 = CreateTicket(
            xanaduSaleId,
            xanadu.Id,
            "AP-REPORT-0000000143",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 30));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(alpha);
            _ = seed.Rides.Add(zulu);
            _ = seed.Rides.Add(xanadu);
            seed.Sales.AddRange(alphaSale, zuluSale, xanaduSale);
            seed.Tickets.AddRange(
                alphaTicket1,
                alphaTicket2,
                zuluTicket1,
                zuluTicket2,
                xanaduTicket1,
                xanaduTicket2);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopRideRow? topRide = await repository.GetTopSellingRideAsync(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topRide);
        Assert.Equal(xanadu.Id, topRide.RideId);
        Assert.Equal("Xanadu", topRide.Name);
        Assert.Equal(2, topRide.TicketCount);
        Assert.Equal(50.50m, topRide.NetAmount);
    }

    [Fact]
    public async Task GetTopSellingRideAsync_OrdersByTicketCountBeforeNetRevenue()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-113",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-109",
            Email = "grace.ride.count@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride alpha = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Alpha",
            TicketPrice = 10.00m,
            IsActive = true,
        };
        Ride zulu = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Zulu",
            TicketPrice = 20.00m,
            IsActive = true,
        };
        var alphaSaleId = Guid.CreateVersion7();
        Sale alphaSale = new()
        {
            Id = alphaSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 30.00m,
        };
        Ticket alphaTicket1 = CreateTicket(
            alphaSaleId,
            alpha.Id,
            "AP-REPORT-0000000167",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        alphaTicket1.UnitPrice = 10.00m;
        Ticket alphaTicket2 = CreateTicket(
            alphaSaleId,
            alpha.Id,
            "AP-REPORT-0000000168",
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 30));
        alphaTicket2.UnitPrice = 10.00m;
        Ticket alphaTicket3 = CreateTicket(
            alphaSaleId,
            alpha.Id,
            "AP-REPORT-0000000169",
            new DateOnly(2026, 12, 10),
            new TimeOnly(11, 0));
        alphaTicket3.UnitPrice = 10.00m;
        var zuluSaleId = Guid.CreateVersion7();
        Sale zuluSale = new()
        {
            Id = zuluSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 40.00m,
        };
        Ticket zuluTicket1 = CreateTicket(
            zuluSaleId,
            zulu.Id,
            "AP-REPORT-0000000170",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 0));
        zuluTicket1.UnitPrice = 20.00m;
        Ticket zuluTicket2 = CreateTicket(
            zuluSaleId,
            zulu.Id,
            "AP-REPORT-0000000171",
            new DateOnly(2026, 12, 10),
            new TimeOnly(12, 30));
        zuluTicket2.UnitPrice = 20.00m;
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(alpha);
            _ = seed.Rides.Add(zulu);
            seed.Sales.AddRange(alphaSale, zuluSale);
            seed.Tickets.AddRange(
                alphaTicket1,
                alphaTicket2,
                alphaTicket3,
                zuluTicket1,
                zuluTicket2);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext db = new(_options);
        ReportRepository repository = new(db);

        // Act
        ReportTopRideRow? topRide = await repository.GetTopSellingRideAsync(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Assert
        Assert.NotNull(topRide);
        Assert.Equal(alpha.Id, topRide.RideId);
        Assert.Equal(3, topRide.TicketCount);
        Assert.Equal(30.00m, topRide.NetAmount);
    }

    private static Sale CreateSale(
        Guid buyerId,
        Guid employeeId,
        DateTimeOffset saleDate,
        decimal totalAmount)
    {
        Sale sale = new()
        {
            Id = Guid.CreateVersion7(),
            BuyerId = buyerId,
            EmployeeId = employeeId,
            SaleDate = saleDate,
            TotalAmount = totalAmount,
        };
        return sale;
    }

    private static (Sale Sale, Ticket Ticket) CreateSale(
        Guid buyerId,
        Guid employeeId,
        Guid rideId,
        DateTimeOffset saleDate,
        string ticketCode)
    {
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyerId,
            EmployeeId = employeeId,
            SaleDate = saleDate,
            TotalAmount = 25.25m,
        };
        Ticket ticket = CreateTicket(
            saleId,
            rideId,
            ticketCode,
            new DateOnly(2026, 12, 10),
            new TimeOnly(10, 0));
        return (sale, ticket);
    }

    private static Ticket CreateTicket(
        Guid saleId,
        Guid rideId,
        string ticketCode,
        DateOnly usageDate,
        TimeOnly usageTime,
        short rescheduleCount = 0,
        DateTimeOffset? checkedInAt = null,
        Guid? checkedInByEmployeeId = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = rideId,
            TicketCode = ticketCode,
            UsageDate = usageDate,
            UsageTime = usageTime,
            UnitPrice = 25.25m,
            RescheduleCount = rescheduleCount,
            CheckedInAt = checkedInAt,
            CheckedInByEmployeeId = checkedInByEmployeeId,
        };
}
