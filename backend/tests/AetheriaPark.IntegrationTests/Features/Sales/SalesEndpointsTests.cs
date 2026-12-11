using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.IntegrationTests.Features.Sales;

[Collection(PostgreSqlCollection.Name)]
public sealed class SalesEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task PostSale_PersistsAuditAndReturnsSpanishSummary()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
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
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(14, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = await db.SaveChangesAsync();
        }

        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = ride.Id,
                        UsageDate = usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        UsageTime = "12:00:00",
                    },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        SaleResponse? sale = await response.Content.ReadFromJsonAsync<SaleResponse>();
        Assert.NotNull(sale);
        Assert.Equal(buyer.Id, sale.Buyer.Id);
        Assert.Equal("Ada", sale.Buyer.FirstName);
        Assert.Equal(30m, sale.TotalAmount);
        SaleTicketResponse responseTicket = Assert.Single(sale.Tickets);
        Assert.Equal(ride.Id, responseTicket.RideId);
        Assert.Equal("Carrusel", responseTicket.RideName);
        Assert.Equal(usageDate, responseTicket.UsageDate);
        Assert.Equal(new TimeOnly(12, 0), responseTicket.UsageTime);
        Assert.Equal(30m, responseTicket.UnitPrice);
        Assert.Matches("^AP-[0-9]{8}-[A-Z0-9]{8}$", responseTicket.TicketCode);

        await using AetheriaParkDbContext readDb = new(_options);
        Sale? storedSale = await readDb.Sales
            .AsNoTracking()
            .Include(stored => stored.Tickets)
            .SingleOrDefaultAsync(stored => stored.Id == sale.Id);
        Assert.NotNull(storedSale);
        Assert.Equal(buyer.Id, storedSale.BuyerId);
        Assert.Equal(employeeId, storedSale.EmployeeId);
        Assert.Equal(30m, storedSale.TotalAmount);
        Assert.Equal(userId, storedSale.CreatedBy);
        Assert.NotEqual(default, storedSale.SaleDate);
        Ticket storedTicket = Assert.Single(storedSale.Tickets);
        Assert.Equal(responseTicket.TicketCode, storedTicket.TicketCode);
        Assert.Equal(30m, storedTicket.UnitPrice);
        Assert.Equal(userId, storedTicket.CreatedBy);
    }

    [Fact]
    public async Task PostSale_PriceSnapshotSurvivesRidePriceEdit()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-SNAPSHOT-001",
            Email = "ada.snapshot@example.com",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(14, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = await db.SaveChangesAsync();
        }

        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = ride.Id,
                        UsageDate = usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        UsageTime = "12:00:00",
                    },
                },
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        SaleResponse? sale = await response.Content.ReadFromJsonAsync<SaleResponse>();
        Assert.NotNull(sale);

        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride storedRide = await db.Rides.SingleAsync(stored => stored.Id == ride.Id);
            storedRide.TicketPrice = 99m;
            _ = await db.SaveChangesAsync();
        }

        // Assert
        await using AetheriaParkDbContext readDb = new(_options);
        Sale? storedSale = await readDb.Sales
            .AsNoTracking()
            .Include(stored => stored.Tickets)
            .SingleOrDefaultAsync(stored => stored.Id == sale.Id);
        Assert.NotNull(storedSale);
        Assert.Equal(30m, storedSale.TotalAmount);
        Ticket storedTicket = Assert.Single(storedSale.Tickets);
        Assert.Equal(30m, storedTicket.UnitPrice);
    }

    [Fact]
    public async Task GetSalesContext_ReturnsParkWindow()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        var parkToday = DateOnly.FromDateTime(parkNow.DateTime);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/sales/context", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SaleContextResponse? context =
            await response.Content.ReadFromJsonAsync<SaleContextResponse>();
        Assert.NotNull(context);
        Assert.Equal(parkToday, context.ParkDate);
        Assert.Equal(parkToday.AddDays(7), context.WindowEndDate);
        Assert.Equal("America/Mexico_City", context.ParkTimeZone);
    }

    [Fact]
    public async Task GetSalesRides_ReturnsOnlyActiveAssignedRides_AndEmptyWhenNone()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient assignedClient = factory.CreateClient();
        using HttpClient unassignedClient = factory.CreateClient();
        (Guid assignedUserId, Guid assignedEmployeeId) =
            await CreateRideOperatorUserAsync();
        (Guid unassignedUserId, Guid unassignedEmployeeId) =
            await CreateRideOperatorUserAsync();
        Ride activeAssigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 20m,
            IsActive = true,
        };
        Ride inactiveAssigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tren Fantasma",
            TicketPrice = 35m,
            IsActive = false,
        };
        Ride activeUnassigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 50m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Rides.AddRange(activeAssigned, inactiveAssigned, activeUnassigned);
            db.EmployeeRides.AddRange(
                new EmployeeRide
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = assignedEmployeeId,
                    RideId = activeAssigned.Id,
                },
                new EmployeeRide
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = assignedEmployeeId,
                    RideId = inactiveAssigned.Id,
                });
            _ = await db.SaveChangesAsync();
        }

        assignedClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", assignedUserId, assignedEmployeeId));
        unassignedClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", unassignedUserId, unassignedEmployeeId));

        // Act
        HttpResponseMessage assignedResponse = await assignedClient.GetAsync(
            new Uri("/api/sales/rides", UriKind.Relative));
        HttpResponseMessage unassignedResponse = await unassignedClient.GetAsync(
            new Uri("/api/sales/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, assignedResponse.StatusCode);
        List<SaleRideResponse>? rides =
            await assignedResponse.Content.ReadFromJsonAsync<List<SaleRideResponse>>();
        Assert.NotNull(rides);
        SaleRideResponse ride = Assert.Single(rides);
        Assert.Equal(activeAssigned.Id, ride.Id);
        Assert.Equal("Carrusel", ride.Name);
        Assert.Equal(20m, ride.TicketPrice);

        Assert.Equal(HttpStatusCode.OK, unassignedResponse.StatusCode);
        List<SaleRideResponse>? unassignedRides =
            await unassignedResponse.Content.ReadFromJsonAsync<List<SaleRideResponse>>();
        Assert.NotNull(unassignedRides);
        Assert.Empty(unassignedRides);
    }

    [Fact]
    public async Task GetSalesSlots_ReturnsRemainingCapacityAndFullSlots()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-SLOTS-001",
            Email = "ada.slots@example.com",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 3,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        Sale sale = new()
        {
            Id = Guid.CreateVersion7(),
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 40m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = db.Sales.Add(sale);
            for (int index = 0; index < 3; index++)
            {
                _ = db.Tickets.Add(
                    CreateSoldTicket(
                        sale.Id,
                        ride.Id,
                        $"AP-SLOT-FULL-{index}",
                        usageDate,
                        new TimeOnly(10, 0)));
            }

            _ = db.Tickets.Add(
                CreateSoldTicket(
                    sale.Id,
                    ride.Id,
                    "AP-SLOT-OPEN-1",
                    usageDate,
                    new TimeOnly(10, 30)));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri(
                $"/api/sales/rides/{ride.Id}/slots?date={usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
                UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        List<SaleSlotResponse>? slots =
            await response.Content.ReadFromJsonAsync<List<SaleSlotResponse>>();
        Assert.NotNull(slots);
        Assert.Collection(
            slots,
            slot =>
            {
                Assert.Equal(new TimeOnly(10, 0), slot.StartTime);
                Assert.Equal(new TimeOnly(10, 30), slot.EndTime);
                Assert.Equal(3, slot.Capacity);
                Assert.Equal(0, slot.Remaining);
            },
            slot =>
            {
                Assert.Equal(new TimeOnly(10, 30), slot.StartTime);
                Assert.Equal(3, slot.Capacity);
                Assert.Equal(2, slot.Remaining);
            },
            slot =>
            {
                Assert.Equal(new TimeOnly(11, 0), slot.StartTime);
                Assert.Equal(3, slot.Capacity);
                Assert.Equal(3, slot.Remaining);
            },
            slot =>
            {
                Assert.Equal(new TimeOnly(11, 30), slot.StartTime);
                Assert.Equal(3, slot.Capacity);
                Assert.Equal(3, slot.Remaining);
                Assert.False(slot.IsPast);
            });
    }

    [Fact]
    public async Task GetSalesSlots_RejectsOutOfWindowDatesAndInactiveRides()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Ride activeRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        Ride inactiveRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tren Fantasma",
            TicketPrice = 15m,
            IsActive = false,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = activeRide.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 3,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Rides.AddRange(activeRide, inactiveRide);
            db.RideSchedules.Add(schedule);
            db.EmployeeRides.AddRange(
                new EmployeeRide
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = employeeId,
                    RideId = activeRide.Id,
                },
                new EmployeeRide
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = employeeId,
                    RideId = inactiveRide.Id,
                });
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        var parkToday = DateOnly.FromDateTime(parkNow.DateTime);
        DateOnly outOfWindowDate = parkToday.AddDays(8);
        DateOnly validDate = parkToday.AddDays(1);

        // Act
        HttpResponseMessage outOfWindowResponse = await client.GetAsync(
            new Uri(
                $"/api/sales/rides/{activeRide.Id}/slots"
                + $"?date={outOfWindowDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
                UriKind.Relative));
        HttpResponseMessage inactiveRideResponse = await client.GetAsync(
            new Uri(
                $"/api/sales/rides/{inactiveRide.Id}/slots"
                + $"?date={validDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
                UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, outOfWindowResponse.StatusCode);
        ProblemDetails? outOfWindowProblem =
            await outOfWindowResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(outOfWindowProblem);
        Assert.Equal("Fecha fuera de ventana", outOfWindowProblem.Title);

        Assert.Equal(HttpStatusCode.BadRequest, inactiveRideResponse.StatusCode);
        ProblemDetails? inactiveRideProblem =
            await inactiveRideResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(inactiveRideProblem);
        Assert.Equal("Atracción no disponible", inactiveRideProblem.Title);
        Assert.Equal(
            "La atracción no está disponible para la venta.",
            inactiveRideProblem.Detail);
    }

    [Fact]
    public async Task PostSale_InvalidSlot_CreatesNothingAndKeepsCapacity()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-INVALID-SLOT-001",
            Email = "ada.invalid@example.com",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 1,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        Sale existingSale = new()
        {
            Id = Guid.CreateVersion7(),
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 10m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = db.Sales.Add(existingSale);
            _ = db.Tickets.Add(
                CreateSoldTicket(
                    existingSale.Id,
                    ride.Id,
                    "AP-INVALID-SLOT-001",
                    usageDate,
                    new TimeOnly(10, 0)));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage fullSlotResponse = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = ride.Id,
                        UsageDate = usageDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "10:00:00",
                    },
                },
            });
        HttpResponseMessage outsideScheduleResponse = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = ride.Id,
                        UsageDate = usageDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "09:00:00",
                    },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, fullSlotResponse.StatusCode);
        ProblemDetails? fullSlotProblem =
            await fullSlotResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(fullSlotProblem);
        Assert.Equal("Franja no disponible", fullSlotProblem.Title);
        Assert.Equal(
            "La franja seleccionada ya no tiene capacidad disponible.",
            fullSlotProblem.Detail);

        Assert.Equal(HttpStatusCode.Conflict, outsideScheduleResponse.StatusCode);
        ProblemDetails? outsideScheduleProblem =
            await outsideScheduleResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(outsideScheduleProblem);
        Assert.Equal("Franja no disponible", outsideScheduleProblem.Title);
        Assert.Equal(
            "La franja seleccionada no está disponible para esta atracción.",
            outsideScheduleProblem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(1, await readDb.Sales.CountAsync());
        Assert.Equal(1, await readDb.Tickets.CountAsync());
    }

    [Fact]
    public async Task PostSale_ConcurrentLastSeat_DoesNotOversell()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient firstClient = factory.CreateClient();
        using HttpClient secondClient = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-CONCURRENT-001",
            Email = "ada.concurrent@example.com",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 1,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = await db.SaveChangesAsync();
        }

        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        string token = CreateTokenForRole("RideOperator", userId, employeeId);
        firstClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        secondClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        var payload = new
        {
            BuyerId = buyer.Id,
            Tickets = new[]
            {
                new
                {
                    RideId = ride.Id,
                    UsageDate = usageDate.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    UsageTime = "10:00:00",
                },
            },
        };

        // Act
        HttpResponseMessage[] responses = await Task.WhenAll(
            firstClient.PostAsJsonAsync("/api/sales", payload),
            secondClient.PostAsJsonAsync("/api/sales", payload));

        // Assert
        _ = Assert.Single(
            responses,
            response => response.StatusCode == HttpStatusCode.Created);
        HttpResponseMessage rejected = Assert.Single(
            responses,
            response => response.StatusCode == HttpStatusCode.Conflict);
        ProblemDetails? problem =
            await rejected.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Franja no disponible", problem.Title);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(1, await readDb.Sales.CountAsync());
        Assert.Equal(1, await readDb.Tickets.CountAsync());
    }

    [Theory]
    [InlineData("EMPTY")]
    [InlineData("NULL")]
    [InlineData("NULL_ELEMENT")]
    public async Task PostSale_RejectsMissingTicketsWithoutCreatingSale(string payloadKind)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        object payload = payloadKind switch
        {
            "EMPTY" => new
            {
                BuyerId = Guid.CreateVersion7(),
                Tickets = Array.Empty<object>(),
            },
            "NULL" => new
            {
                BuyerId = Guid.CreateVersion7(),
                Tickets = (object?)null,
            },
            _ => new
            {
                BuyerId = Guid.CreateVersion7(),
                Tickets = new object?[] { null },
            },
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/sales", payload);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        string expectedMessage = payloadKind == "NULL_ELEMENT"
            ? "Cada ticket debe incluir sus datos."
            : "La venta debe incluir al menos un ticket.";
        Assert.Contains(
            problem.Errors.SelectMany(entry => entry.Value),
            message => message == expectedMessage);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(0, await readDb.Sales.CountAsync());
        Assert.Equal(0, await readDb.Tickets.CountAsync());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public async Task PostSale_DateOutsideWindow_ReturnsSpanishProblemAndCreatesNothing(
        int dayOffset)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        DateOnly usageDate = DateOnly.FromDateTime(parkNow.DateTime).AddDays(dayOffset);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = Guid.CreateVersion7(),
                Tickets = new[]
                {
                    new
                    {
                        RideId = Guid.CreateVersion7(),
                        UsageDate = usageDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "12:00:00",
                    },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Fecha fuera de ventana", problem.Title);
        Assert.Equal(
            "La fecha de uso debe estar entre la fecha actual del parque "
                + "y 7 días posteriores.",
            problem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(0, await readDb.Sales.CountAsync());
        Assert.Equal(0, await readDb.Tickets.CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PostSale_UnknownOrRemovedBuyer_ReturnsNotFoundAndCreatesNothing(
        bool removed)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = $"BUY-{Guid.NewGuid():N}"[..16],
            DeletedAt = removed ? DateTimeOffset.UtcNow : null,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(14, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 5,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        DateOnly usageDate = DateOnly.FromDateTime(parkNow.DateTime).AddDays(1);
        Guid buyerId = removed ? buyer.Id : Guid.CreateVersion7();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyerId,
                Tickets = new[]
                {
                    new
                    {
                        RideId = ride.Id,
                        UsageDate = usageDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "12:00:00",
                    },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Comprador no encontrado", problem.Title);
        Assert.Equal("El comprador no existe.", problem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(0, await readDb.Sales.CountAsync());
        Assert.Equal(0, await readDb.Tickets.CountAsync());
    }

    [Fact]
    public async Task PostSale_TicketCodeCollision_RegeneratesAndPersistsSale()
    {
        // Arrange
        const string CollidingCode = "AP-20261207-COLLIDE1";
        const string RetryCode = "AP-20261207-UNIQUE01";
        await using AetheriaParkWebApplicationFactory factory = new(
            fixture,
            services => _ = services.Replace(
                ServiceDescriptor.Singleton<ITicketCodeGenerator>(
                    new SequenceTicketCodeGenerator([CollidingCode, RetryCode]))));
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = $"BUY-{Guid.NewGuid():N}"[..16],
            Email = "ada.collision@example.com",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 10m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(14, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 5,
        };
        Sale seededSale = new()
        {
            Id = Guid.CreateVersion7(),
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 10m,
        };
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        var parkToday = DateOnly.FromDateTime(parkNow.DateTime);
        DateOnly usageDate = parkToday.AddDays(1);
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = db.Sales.Add(seededSale);
            _ = db.Tickets.Add(
                CreateSoldTicket(
                    seededSale.Id,
                    ride.Id,
                    CollidingCode,
                    parkToday.AddDays(5),
                    new TimeOnly(10, 0)));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                new
                {
                    RideId = ride.Id,
                    UsageDate = usageDate.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    UsageTime = "12:00:00",
                },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        SaleResponse? sale = await response.Content.ReadFromJsonAsync<SaleResponse>();
        Assert.NotNull(sale);
        Assert.NotEqual(seededSale.Id, sale.Id);
        SaleTicketResponse ticket = Assert.Single(sale.Tickets);
        Assert.Equal(RetryCode, ticket.TicketCode);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(2, await readDb.Sales.CountAsync());
        Assert.Equal(2, await readDb.Tickets.CountAsync());
        Ticket storedTicket = await readDb.Tickets
            .AsNoTracking()
            .SingleAsync(stored => stored.TicketCode == RetryCode);
        Assert.Equal(sale.Id, storedTicket.SaleId);
    }

    [Theory]
    [InlineData("POST", null, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "Admin", HttpStatusCode.Forbidden)]
    [InlineData("GET_RIDES", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET_RIDES", "Admin", HttpStatusCode.Forbidden)]
    [InlineData("GET_CONTEXT", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET_CONTEXT", "Admin", HttpStatusCode.Forbidden)]
    [InlineData("GET_SLOTS", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET_SLOTS", "Admin", HttpStatusCode.Forbidden)]
    public async Task SalesEndpoints_DenyAdminAndUnauthenticated(
            string action,
            string? role,
            HttpStatusCode expectedStatus)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        if (role is not null)
        {
            await AuthenticateAsAdminAsync(client);
        }

        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        object payload = new
        {
            BuyerId = Guid.CreateVersion7(),
            Tickets = Array.Empty<object>(),
        };
        using HttpRequestMessage request = action switch
        {
            "POST" => new HttpRequestMessage(HttpMethod.Post, "/api/sales")
            {
                Content = JsonContent.Create(payload),
            },
            "GET_RIDES" => new HttpRequestMessage(HttpMethod.Get, "/api/sales/rides"),
            "GET_CONTEXT" => new HttpRequestMessage(HttpMethod.Get, "/api/sales/context"),
            _ => new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/sales/rides/{Guid.CreateVersion7()}/slots"
                + $"?date={usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"),
        };

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(0, await db.Sales.CountAsync());
    }

    [Fact]
    public async Task PostSale_UnassignedOrInactiveRide_Returns403Or400Spanish()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-RIDE-ACCESS-001",
            Email = "ada.access@example.com",
        };
        Ride inactiveAssignedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tren Fantasma",
            TicketPrice = 30m,
            IsActive = false,
        };
        Ride activeUnassignedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 40m,
            IsActive = true,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = inactiveAssignedRide.Id,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            db.Rides.AddRange(inactiveAssignedRide, activeUnassignedRide);
            _ = db.EmployeeRides.Add(assignment);
            _ = await db.SaveChangesAsync();
        }

        var usageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage inactiveResponse = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = inactiveAssignedRide.Id,
                        UsageDate = usageDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "10:00:00",
                    },
                },
            });
        HttpResponseMessage unassignedResponse = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = activeUnassignedRide.Id,
                        UsageDate = usageDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "10:00:00",
                    },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, inactiveResponse.StatusCode);
        ProblemDetails? inactiveProblem =
            await inactiveResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(inactiveProblem);
        Assert.Equal("Atracción no disponible", inactiveProblem.Title);
        Assert.Equal(
            "La atracción no está disponible para la venta.",
            inactiveProblem.Detail);

        Assert.Equal(HttpStatusCode.Forbidden, unassignedResponse.StatusCode);
        ProblemDetails? unassignedProblem =
            await unassignedResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(unassignedProblem);
        Assert.Equal("Acceso denegado", unassignedProblem.Title);
        Assert.Equal("No tienes acceso a esta atracción.", unassignedProblem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(0, await readDb.Sales.CountAsync());
        Assert.Equal(0, await readDb.Tickets.CountAsync());
    }

    private static Ticket CreateSoldTicket(
        Guid saleId,
        Guid rideId,
        string ticketCode,
        DateOnly usageDate,
        TimeOnly usageTime) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = rideId,
            TicketCode = ticketCode,
            UsageDate = usageDate,
            UsageTime = usageTime,
            UnitPrice = 10m,
        };

    private async Task<(Guid UserId, Guid EmployeeId)> CreateRideOperatorUserAsync()
    {
        string suffix = Guid.CreateVersion7().ToString("N")[..20];
        await using AetheriaParkDbContext db = new(_options);
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = $"OP-{suffix}",
            Email = $"{suffix}@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            Employee = employee,
            Username = $"operator-{suffix}",
            PasswordHash = "hash",
            IsActive = true,
        };
        _ = db.Employees.Add(employee);
        _ = db.Users.Add(user);
        _ = await db.SaveChangesAsync();
        return (user.Id, employee.Id);
    }

    private static string CreateTokenForRole(string role, Guid userId, Guid employeeId)
    {
        SymmetricSecurityKey signingKey = new(
            Encoding.UTF8.GetBytes(AetheriaParkWebApplicationFactory.SigningKey));
        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = "AetheriaPark",
            Audience = "AetheriaParkPortal",
            Expires = DateTime.UtcNow.AddMinutes(5),
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", employeeId.ToString()),
                new Claim("name", "Grace Hopper"),
                new Claim("role", role),
                new Claim("userId", userId.ToString()),
            ]),
            SigningCredentials = new SigningCredentials(
                signingKey,
                SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private static async Task AuthenticateAsAdminAsync(HttpClient client)
    {
        HttpResponseMessage loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = "admin", Password = "ChangeMe123!" });
        loginResponse.EnsureSuccessStatusCode();
        LoginResponse? login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);
    }

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);

    private sealed class SequenceTicketCodeGenerator(IReadOnlyList<string> codes)
        : ITicketCodeGenerator
    {
        private int _index;

        public string Generate(DateOnly parkDate)
        {
            string code = codes[Math.Min(_index, codes.Count - 1)];
            _index++;
            return code;
        }
    }
}
