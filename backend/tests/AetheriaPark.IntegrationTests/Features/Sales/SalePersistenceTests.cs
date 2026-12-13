using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Persistence;
using AetheriaPark.Data.Persistence.Interceptors;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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
            new DateOnly(2026, 12, 7),
            new TimeOnly(18, 30),
            ride.TicketPrice);
        Ticket secondTicket = CreateTicket(
            saleId,
            ride.Id,
            "AP-20261207-00000002",
            new DateOnly(2026, 12, 7),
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

    [Fact]
    public async Task SalePersistence_EnforcesUniqueTicketCodeAndCheckConstraints()
    {
        // Arrange
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-CONSTRAINT-001",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-CONSTRAINT-001",
            Email = "grace.constraints@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 40m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            _ = await seed.SaveChangesAsync();
        }

        var firstSaleId = Guid.CreateVersion7();
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Sales.Add(
                CreateSale(firstSaleId, buyer.Id, operatorEmployee.Id, 40m));
            Ticket ticket = CreateTicket(
                firstSaleId,
                ride.Id,
                "AP-20261207-00000001",
                new DateOnly(2026, 12, 7),
                new TimeOnly(10, 0),
                40m);
            _ = db.Tickets.Add(ticket);
            _ = await db.SaveChangesAsync();
            ticket.DeletedAt = DateTimeOffset.UtcNow;
            _ = await db.SaveChangesAsync();
        }

        // Act
        DbUpdateException duplicateCodeException = await SaveInvalidAsync(db =>
        {
            var duplicateSaleId = Guid.CreateVersion7();
            _ = db.Sales.Add(
                CreateSale(duplicateSaleId, buyer.Id, operatorEmployee.Id, 40m));
            _ = db.Tickets.Add(
                CreateTicket(
                    duplicateSaleId,
                    ride.Id,
                    "AP-20261207-00000001",
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(10, 0),
                    40m));
        });

        // Assert
        AssertConstraintViolation(duplicateCodeException, "ux_tickets_ticket_code");

        // Arrange
        DbUpdateException negativeTotalException = await SaveInvalidAsync(db =>
            _ = db.Sales.Add(
                CreateSale(Guid.CreateVersion7(), buyer.Id, operatorEmployee.Id, -1m)));

        // Act
        // Assert
        AssertConstraintViolation(
            negativeTotalException,
            "ck_sales_total_amount_non_negative");

        // Arrange
        DbUpdateException negativePriceException = await SaveInvalidAsync(db =>
        {
            var invalidSaleId = Guid.CreateVersion7();
            _ = db.Sales.Add(
                CreateSale(invalidSaleId, buyer.Id, operatorEmployee.Id, 0m));
            _ = db.Tickets.Add(
                CreateTicket(
                    invalidSaleId,
                    ride.Id,
                    "AP-20261207-00000002",
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(11, 0),
                    -0.01m));
        });

        // Assert
        AssertConstraintViolation(
            negativePriceException,
            "ck_tickets_unit_price_non_negative");

        // Arrange
        DbUpdateException rescheduleException = await SaveInvalidAsync(db =>
        {
            var invalidSaleId = Guid.CreateVersion7();
            _ = db.Sales.Add(
                CreateSale(invalidSaleId, buyer.Id, operatorEmployee.Id, 40m));
            _ = db.Tickets.Add(
                CreateTicket(
                    invalidSaleId,
                    ride.Id,
                    "AP-20261207-00000003",
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(12, 0),
                    40m,
                    rescheduleCount: 2));
        });

        // Assert
        AssertConstraintViolation(rescheduleException, "ck_tickets_reschedule_count");

        // Arrange
        DbUpdateException checkInPairException = await SaveInvalidAsync(db =>
        {
            var invalidSaleId = Guid.CreateVersion7();
            _ = db.Sales.Add(
                CreateSale(invalidSaleId, buyer.Id, operatorEmployee.Id, 40m));
            _ = db.Tickets.Add(
                CreateTicket(
                    invalidSaleId,
                    ride.Id,
                    "AP-20261207-00000004",
                    new DateOnly(2026, 12, 7),
                    new TimeOnly(13, 0),
                    40m,
                    checkedInAt: DateTimeOffset.UtcNow));
        });

        // Assert
        AssertConstraintViolation(checkInPairException, "ck_tickets_checked_in_pair");
    }

    [Fact]
    public async Task Migrations_UseSnakeCaseTicketCheckInIndex()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);

        // Act
        List<string> indexNames = await db.Database
            .SqlQueryRaw<string>(
                "SELECT indexname AS \"Value\" FROM pg_indexes WHERE tablename = 'tickets'")
            .ToListAsync();

        // Assert
        Assert.Contains("ix_tickets_checked_in_by_employee_id", indexNames);
        Assert.DoesNotContain("IX_tickets_checked_in_by_employee_id", indexNames);
    }

    [Fact]
    public async Task LockRidesAsync_BlocksConcurrentWritersUntilReleased()
    {
        // Arrange
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Rides.Add(ride);
            _ = await seed.SaveChangesAsync();
        }

        await using AetheriaParkDbContext firstDb = new(_options);
        await using AetheriaParkDbContext secondDb = new(_options);
        SaleRepository firstRepository = new(firstDb);
        SaleRepository secondRepository = new(secondDb);
        await secondDb.Database.OpenConnectionAsync();
        await secondDb.Database.CloseConnectionAsync();
        IRideWriteLock firstLock = await firstRepository.LockRidesAsync(
            [ride.Id],
            CancellationToken.None);
        TaskCompletionSource<bool> secondLockAcquired = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        // Act: start a second writer while the first lock is held
        var secondWriter = Task.Run(async () =>
        {
            await using IRideWriteLock secondLock = await secondRepository.LockRidesAsync(
                [ride.Id],
                CancellationToken.None);
            secondLockAcquired.TrySetResult(true);
            await secondLock.CommitAsync(CancellationToken.None);
        });
        await Task.Delay(TimeSpan.FromMilliseconds(500));

        // Assert: the second writer stays blocked until the first lock is released
        Assert.False(secondWriter.IsCompleted);
        Assert.False(secondLockAcquired.Task.IsCompleted);

        await firstLock.DisposeAsync();
        using CancellationTokenSource completionTimeout = new(TimeSpan.FromSeconds(10));
        await secondWriter.WaitAsync(completionTimeout.Token);
        _ = await secondLockAcquired.Task.WaitAsync(completionTimeout.Token);
    }

    private static Sale CreateSale(
            Guid saleId,
            Guid buyerId,
            Guid employeeId,
            decimal totalAmount) =>
            new()
            {
                Id = saleId,
                BuyerId = buyerId,
                EmployeeId = employeeId,
                SaleDate = DateTimeOffset.UtcNow,
                TotalAmount = totalAmount,
            };

    private async Task<DbUpdateException> SaveInvalidAsync(
        Action<AetheriaParkDbContext> arrange)
    {
        await using AetheriaParkDbContext db = new(_options);
        arrange(db);
        return await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private static void AssertConstraintViolation(
        DbUpdateException exception,
        string constraintName)
    {
        PostgresException postgresException =
            Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(constraintName, postgresException.ConstraintName);
    }

    private static Ticket CreateTicket(
        Guid saleId,
        Guid rideId,
        string ticketCode,
        DateOnly usageDate,
        TimeOnly usageTime,
        decimal unitPrice,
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
            UnitPrice = unitPrice,
            RescheduleCount = rescheduleCount,
            CheckedInAt = checkedInAt,
            CheckedInByEmployeeId = checkedInByEmployeeId,
        };

    private sealed class FixedAuditActorAccessor(Guid userId) : IAuditActorAccessor
    {
        public Guid? UserId => userId;
    }
}
