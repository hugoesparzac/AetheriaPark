using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Persistence;
using AetheriaPark.Data.Persistence.Interceptors;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Sales;

[Collection(PostgreSqlCollection.Name)]
public sealed class SalePersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task SalePersistence_PersistsSaleTicketsWithAuditAttribution()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-SALE-001",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-SALE-001",
            Email = "grace@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            _ = await seed.SaveChangesAsync();
        }

        var actorUserId = Guid.CreateVersion7();
        DbContextOptions<AetheriaParkDbContext> auditOptions =
            new DbContextOptionsBuilder<AetheriaParkDbContext>()
                .UseNpgsql(fixture.ConnectionString)
                .AddInterceptors(
                    new AuditSaveChangesInterceptor(new FixedAuditActorAccessor(actorUserId)))
                .Options;
        var saleId = Guid.CreateVersion7();
        DateTimeOffset saleDate =
            new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
        Ticket firstTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-20261207-00000001",
            saleDate.UtcDateTime.Date,
            new TimeOnly(18, 30),
            ride.TicketPrice);
        Ticket secondTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-20261207-00000002",
            saleDate.UtcDateTime.Date,
            new TimeOnly(18, 30),
            ride.TicketPrice);
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = saleDate,
            TotalAmount = firstTicket.UnitPrice + secondTicket.UnitPrice,
        };

        // Act
        await using (AetheriaParkDbContext db = new(auditOptions))
        {
            _ = db.Sales.Add(sale);
            db.Tickets.AddRange(firstTicket, secondTicket);
            _ = await db.SaveChangesAsync();
        }

        await using AetheriaParkDbContext readDb = new(_options);
        Sale? storedSale = await readDb.Sales
            .AsNoTracking()
            .Include(stored => stored.Tickets)
            .SingleOrDefaultAsync(stored => stored.Id == saleId);

        // Assert
        Assert.NotNull(storedSale);
        Assert.Equal(buyer.Id, storedSale.BuyerId);
        Assert.Equal(operatorEmployee.Id, storedSale.EmployeeId);
        Assert.Equal(saleDate, storedSale.SaleDate);
        Assert.Equal(50.50m, storedSale.TotalAmount);
        Assert.Equal(actorUserId, storedSale.CreatedBy);
        Assert.NotEqual(default, storedSale.CreatedAt);

        Assert.Equal(2, storedSale.Tickets.Count);
        Ticket storedTicket = Assert.Single(
            storedSale.Tickets,
            ticket => ticket.TicketCode == "AP-20261207-00000001");
        Assert.Equal(ride.Id, storedTicket.RideId);
        Assert.Equal(new DateOnly(2026, 12, 7), storedTicket.UsageDate);
        Assert.Equal(new TimeOnly(18, 30), storedTicket.UsageTime);
        Assert.Equal(25.25m, storedTicket.UnitPrice);
        Assert.Equal(0, storedTicket.RescheduleCount);
        Assert.Null(storedTicket.CheckedInAt);
        Assert.Null(storedTicket.CheckedInByEmployeeId);
        Assert.Equal(actorUserId, storedTicket.CreatedBy);
        Assert.NotEqual(default, storedTicket.CreatedAt);
    }

    private static Ticket CreateTicket(
        Guid saleId,
        Guid rideId,
        string ticketCode,
        DateTime usageDate,
        TimeOnly usageTime,
        decimal unitPrice) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = rideId,
            TicketCode = ticketCode,
            UsageDate = DateOnly.FromDateTime(usageDate),
            UsageTime = usageTime,
            UnitPrice = unitPrice,
        };

    private sealed class FixedAuditActorAccessor(Guid userId) : IAuditActorAccessor
    {
        public Guid? UserId => userId;
    }
}
