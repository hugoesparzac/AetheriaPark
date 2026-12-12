using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AetheriaPark.Business.Common;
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
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.IntegrationTests.Features.Sales;

[Collection(PostgreSqlCollection.Name)]
public sealed class SaleTicketActionEndpointsTests(PostgreSqlFixture fixture)
    : IAsyncLifetime
{
    public enum InvalidAction
    {
        RescheduleWithin24Hours,
        RescheduleCheckedIn,
        RescheduleAlreadyRescheduled,
        RescheduleFullSlot,
        RescheduleOutsideWindow,
        RescheduleInactiveRide,
        CancelWithin24Hours,
        CancelUnassignedRide,
        CancelSaleWithIneligibleTicket,
    }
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
    public async Task RescheduleTicket_PersistsNewSlotConsumesRescheduleAndFreesOldCapacity()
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
            DocumentNumber = $"BUY-RESCHEDULE-{Guid.CreateVersion7():N}"[..30],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        DateOnly parkDate = GetParkDate();
        DateOnly usageDate = parkDate.AddDays(2);
        var originalTime = new TimeOnly(10, 0);
        var targetTime = new TimeOnly(8, 0);
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        string ticketCode = $"AP-RESCHEDULE-{Guid.CreateVersion7():N}"[..32];
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 30m,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = ticketCode,
            UsageDate = usageDate,
            UsageTime = originalTime,
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
            new
            {
                UsageDate = usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                UsageTime = targetTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SaleTicketResponse? updated =
            await response.Content.ReadFromJsonAsync<SaleTicketResponse>();
        Assert.NotNull(updated);
        Assert.Equal(ticketId, updated.Id);
        Assert.Equal(ticketCode, updated.TicketCode);
        Assert.Equal(usageDate, updated.UsageDate);
        Assert.Equal(targetTime, updated.UsageTime);
        Assert.Equal(30m, updated.UnitPrice);
        Assert.Equal(1, updated.RescheduleCount);
        Assert.False(updated.CanReschedule);
        Assert.True(updated.CanCancel);

        await using AetheriaParkDbContext readDb = new(_options);
        Ticket storedTicket = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == ticketId);
        Assert.Equal(usageDate, storedTicket.UsageDate);
        Assert.Equal(targetTime, storedTicket.UsageTime);
        Assert.Equal(1, storedTicket.RescheduleCount);
        Assert.Equal(ticketCode, storedTicket.TicketCode);
        Assert.Equal(30m, storedTicket.UnitPrice);
        Assert.NotNull(storedTicket.UpdatedAt);
        Sale storedSale = await readDb.Sales.SingleAsync(stored => stored.Id == saleId);
        Assert.Equal(30m, storedSale.TotalAmount);
        Assert.Equal(
            0,
            await readDb.Tickets.CountAsync(stored =>
                stored.RideId == ride.Id
                && stored.UsageDate == usageDate
                && stored.UsageTime == originalTime));
        Assert.Equal(
            1,
            await readDb.Tickets.CountAsync(stored =>
                stored.RideId == ride.Id
                && stored.UsageDate == usageDate
                && stored.UsageTime == targetTime));
    }

    [Fact]
    public async Task RescheduleTicket_ConcurrentRequestsCannotOversellLastSlot()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = $"BUY-CONCURRENT-{Guid.CreateVersion7():N}"[..30],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 1,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        DateOnly usageDate = GetParkDate().AddDays(2);
        var firstOriginalTime = new TimeOnly(10, 0);
        var secondOriginalTime = new TimeOnly(10, 30);
        var targetTime = new TimeOnly(8, 0);
        var firstSaleId = Guid.CreateVersion7();
        var secondSaleId = Guid.CreateVersion7();
        var firstTicketId = Guid.CreateVersion7();
        var secondTicketId = Guid.CreateVersion7();
        Sale firstSale = new()
        {
            Id = firstSaleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 30m,
        };
        Sale secondSale = new()
        {
            Id = secondSaleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 30m,
        };
        Ticket firstTicket = new()
        {
            Id = firstTicketId,
            SaleId = firstSaleId,
            RideId = ride.Id,
            TicketCode = $"AP-CONCURRENT-A-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = firstOriginalTime,
            UnitPrice = 30m,
        };
        Ticket secondTicket = new()
        {
            Id = secondTicketId,
            SaleId = secondSaleId,
            RideId = ride.Id,
            TicketCode = $"AP-CONCURRENT-B-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = secondOriginalTime,
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            db.Sales.AddRange(firstSale, secondSale);
            db.Tickets.AddRange(firstTicket, secondTicket);
            _ = await db.SaveChangesAsync();
        }

        string token = CreateTokenForRole("RideOperator", userId, employeeId);
        var body = new
        {
            UsageDate = usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            UsageTime = targetTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        };

        async Task<(HttpStatusCode Status, SaleTicketResponse? Ticket, ProblemDetails? Problem)>
            RescheduleAsync(Guid saleId, Guid ticketId)
        {
            using HttpClient requestClient = factory.CreateClient();
            requestClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
            using HttpResponseMessage response = await requestClient.PostAsJsonAsync(
                $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
                body);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                SaleTicketResponse? ticket =
                    await response.Content.ReadFromJsonAsync<SaleTicketResponse>();
                return (response.StatusCode, ticket, null);
            }

            ProblemDetails? problem =
                await response.Content.ReadFromJsonAsync<ProblemDetails>();
            return (response.StatusCode, null, problem);
        }

        // Act
        (HttpStatusCode Status, SaleTicketResponse? Ticket, ProblemDetails? Problem)[]
            results = await Task.WhenAll(
                RescheduleAsync(firstSaleId, firstTicketId),
                RescheduleAsync(secondSaleId, secondTicketId));

        // Assert
        Assert.Equal(1, results.Count(result => result.Status == HttpStatusCode.OK));
        (HttpStatusCode Status, SaleTicketResponse? Ticket, ProblemDetails? Problem) rejected =
            Assert.Single(
                results,
                result => result.Status == HttpStatusCode.Conflict);
        Assert.NotNull(rejected.Problem);
        Assert.Equal("Franja no disponible", rejected.Problem.Title);
        Assert.Equal(
            "La franja seleccionada ya no tiene capacidad disponible.",
            rejected.Problem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Assert.Equal(
            1,
            await readDb.Tickets.CountAsync(stored =>
                stored.RideId == ride.Id
                && stored.UsageDate == usageDate
                && stored.UsageTime == targetTime));
        Assert.Equal(
            1,
            await readDb.Tickets.CountAsync(stored =>
                (stored.Id == firstTicketId || stored.Id == secondTicketId)
                && stored.RescheduleCount == 1));
        int ticketsAtOriginalSlots = await readDb.Tickets.CountAsync(stored =>
            (stored.Id == firstTicketId && stored.UsageTime == firstOriginalTime)
            || (stored.Id == secondTicketId && stored.UsageTime == secondOriginalTime));
        Assert.Equal(1, ticketsAtOriginalSlots);
    }

    [Fact]
    public async Task CancelTicket_RecalculatesTotalAndFreesSlotCapacity()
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
            DocumentNumber = $"BUY-CANCEL-{Guid.CreateVersion7():N}"[..30],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        DateOnly usageDate = GetParkDate().AddDays(2);
        var canceledTime = new TimeOnly(10, 0);
        var remainingTime = new TimeOnly(10, 30);
        var saleId = Guid.CreateVersion7();
        var canceledTicketId = Guid.CreateVersion7();
        var remainingTicketId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 50m,
        };
        Ticket canceledTicket = new()
        {
            Id = canceledTicketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = $"AP-CANCEL-A-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = canceledTime,
            UnitPrice = 30m,
        };
        Ticket remainingTicket = new()
        {
            Id = remainingTicketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = $"AP-CANCEL-B-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = remainingTime,
            UnitPrice = 20m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = db.Sales.Add(sale);
            db.Tickets.AddRange(canceledTicket, remainingTicket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri($"/api/sales/{saleId}/tickets/{canceledTicketId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SaleTicketCancellationResponse? cancellation =
            await response.Content.ReadFromJsonAsync<SaleTicketCancellationResponse>();
        Assert.NotNull(cancellation);
        Assert.Equal(20m, cancellation.TotalAmount);
        Assert.False(cancellation.SaleCanceled);

        await using AetheriaParkDbContext readDb = new(_options);
        Ticket storedCanceled = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == canceledTicketId);
        Assert.NotNull(storedCanceled.DeletedAt);
        Assert.NotNull(storedCanceled.UpdatedAt);
        Ticket storedRemaining = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == remainingTicketId);
        Assert.Null(storedRemaining.DeletedAt);
        Sale storedSale = await readDb.Sales.SingleAsync(stored => stored.Id == saleId);
        Assert.Equal(20m, storedSale.TotalAmount);
        Assert.Equal(
            0,
            await readDb.Tickets.CountAsync(stored =>
                stored.RideId == ride.Id
                && stored.UsageDate == usageDate
                && stored.UsageTime == canceledTime));
        Assert.Equal(
            1,
            await readDb.Tickets.CountAsync(stored =>
                stored.RideId == ride.Id
                && stored.UsageDate == usageDate
                && stored.UsageTime == remainingTime));
    }

    [Fact]
    public async Task CancelTicket_AutoCancelsLastTicketAndHidesSaleFromHistory()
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
            DocumentNumber = $"BUY-LAST-{Guid.CreateVersion7():N}"[..30],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = ride.Id,
        };
        DateOnly usageDate = GetParkDate().AddDays(2);
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 30m,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = $"AP-LAST-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri($"/api/sales/{saleId}/tickets/{ticketId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SaleTicketCancellationResponse? cancellation =
            await response.Content.ReadFromJsonAsync<SaleTicketCancellationResponse>();
        Assert.NotNull(cancellation);
        Assert.Equal(0m, cancellation.TotalAmount);
        Assert.True(cancellation.SaleCanceled);

        await using AetheriaParkDbContext readDb = new(_options);
        Sale storedSale = await readDb.Sales
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == saleId);
        Assert.NotNull(storedSale.DeletedAt);
        Ticket storedTicket = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == ticketId);
        Assert.NotNull(storedTicket.DeletedAt);

        HttpResponseMessage detailResponse = await client.GetAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, detailResponse.StatusCode);
        HttpResponseMessage historyResponse = await client.GetAsync(
            new Uri("/api/sales", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        PagedResult<SaleListItemResponse>? history =
            await historyResponse.Content.ReadFromJsonAsync<PagedResult<SaleListItemResponse>>();
        Assert.NotNull(history);
        Assert.DoesNotContain(history.Items, item => item.Id == saleId);
        Assert.Equal(0, history.TotalCount);
    }

    [Fact]
    public async Task CancelSale_CascadesSoftDeleteAndFreesAllSlotCapacity()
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
            DocumentNumber = $"BUY-SALE-CANCEL-{Guid.CreateVersion7():N}"[..30],
        };
        Ride firstRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        Ride secondRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Montaña {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule firstSchedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = firstRide.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        RideSchedule secondSchedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = secondRide.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide firstAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = firstRide.Id,
        };
        EmployeeRide secondAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = secondRide.Id,
        };
        DateOnly usageDate = GetParkDate().AddDays(2);
        var saleId = Guid.CreateVersion7();
        var firstTicketId = Guid.CreateVersion7();
        var secondTicketId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 60m,
        };
        Ticket firstTicket = new()
        {
            Id = firstTicketId,
            SaleId = saleId,
            RideId = firstRide.Id,
            TicketCode = $"AP-SALE-CANCEL-A-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 30m,
        };
        Ticket secondTicket = new()
        {
            Id = secondTicketId,
            SaleId = saleId,
            RideId = secondRide.Id,
            TicketCode = $"AP-SALE-CANCEL-B-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = new TimeOnly(11, 0),
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            db.Rides.AddRange(firstRide, secondRide);
            db.RideSchedules.AddRange(firstSchedule, secondSchedule);
            db.EmployeeRides.AddRange(firstAssignment, secondAssignment);
            _ = db.Sales.Add(sale);
            db.Tickets.AddRange(firstTicket, secondTicket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using AetheriaParkDbContext readDb = new(_options);
        Sale storedSale = await readDb.Sales
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == saleId);
        Assert.NotNull(storedSale.DeletedAt);
        List<Ticket> storedTickets = await readDb.Tickets
            .IgnoreQueryFilters()
            .Where(stored => stored.SaleId == saleId)
            .ToListAsync();
        Assert.Equal(2, storedTickets.Count);
        Assert.All(storedTickets, storedTicket => Assert.NotNull(storedTicket.DeletedAt));
        Assert.Equal(0, await readDb.Tickets.CountAsync(
            stored => stored.RideId == firstRide.Id));
        Assert.Equal(0, await readDb.Tickets.CountAsync(
            stored => stored.RideId == secondRide.Id));

        HttpResponseMessage detailResponse = await client.GetAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, detailResponse.StatusCode);
        HttpResponseMessage historyResponse = await client.GetAsync(
            new Uri("/api/sales", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        PagedResult<SaleListItemResponse>? history =
            await historyResponse.Content.ReadFromJsonAsync<PagedResult<SaleListItemResponse>>();
        Assert.NotNull(history);
        Assert.DoesNotContain(history.Items, item => item.Id == saleId);
        Assert.Equal(0, history.TotalCount);
    }

    [Theory]
    [InlineData(
        InvalidAction.RescheduleWithin24Hours,
        HttpStatusCode.Conflict,
        "Acción no permitida",
        "Solo puedes reprogramar tickets con más de 24 horas de anticipación.")]
    [InlineData(
        InvalidAction.RescheduleCheckedIn,
        HttpStatusCode.Conflict,
        "Acción no permitida",
        "El ticket ya fue utilizado y no puede reprogramarse.")]
    [InlineData(
        InvalidAction.RescheduleAlreadyRescheduled,
        HttpStatusCode.Conflict,
        "Acción no permitida",
        "El ticket ya fue reprogramado una vez.")]
    [InlineData(
        InvalidAction.RescheduleFullSlot,
        HttpStatusCode.Conflict,
        "Franja no disponible",
        "La franja seleccionada ya no tiene capacidad disponible.")]
    [InlineData(
        InvalidAction.RescheduleOutsideWindow,
        HttpStatusCode.BadRequest,
        "Fecha fuera de ventana",
        "La fecha de uso debe estar entre la fecha actual del parque y 7 días posteriores.")]
    [InlineData(
        InvalidAction.RescheduleInactiveRide,
        HttpStatusCode.BadRequest,
        "Atracción no disponible",
        "La atracción no está disponible para la venta.")]
    [InlineData(
        InvalidAction.CancelWithin24Hours,
        HttpStatusCode.Conflict,
        "Acción no permitida",
        "Solo puedes cancelar tickets con más de 24 horas de anticipación.")]
    [InlineData(
        InvalidAction.CancelUnassignedRide,
        HttpStatusCode.Forbidden,
        "Acceso denegado",
        "No tienes acceso a esta atracción.")]
    [InlineData(
        InvalidAction.CancelSaleWithIneligibleTicket,
        HttpStatusCode.Conflict,
        "Acción no permitida",
        "El ticket ya fue utilizado y no puede cancelarse.")]
    public async Task TicketActions_RejectInvalidRequestsWithSpanishProblemsAndNoWrites(
        InvalidAction action,
        HttpStatusCode expectedStatus,
        string expectedTitle,
        string expectedDetail)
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
            DocumentNumber = $"BUY-INVALID-{Guid.CreateVersion7():N}"[..30],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = action != InvalidAction.RescheduleInactiveRide,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = action == InvalidAction.RescheduleFullSlot ? 1 : 10,
        };
        DateOnly parkDate = GetParkDate();
        DateOnly usageDate = parkDate.AddDays(2);
        var usageTime = new TimeOnly(10, 0);
        var targetTime = new TimeOnly(8, 0);
        if (action is InvalidAction.RescheduleWithin24Hours
            or InvalidAction.CancelWithin24Hours)
        {
            DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
                DateTimeOffset.UtcNow,
                TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
            usageDate = DateOnly.FromDateTime(parkNow.DateTime).AddDays(1);
            usageTime = new TimeOnly(
                parkNow.Hour,
                parkNow.Minute,
                parkNow.Second);
        }

        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = action == InvalidAction.CancelSaleWithIneligibleTicket ? 60m : 30m,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = $"AP-INVALID-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = usageTime,
            UnitPrice = 30m,
            RescheduleCount = action == InvalidAction.RescheduleAlreadyRescheduled
                ? (short)1
                : (short)0,
            CheckedInAt = action is InvalidAction.RescheduleCheckedIn
                or InvalidAction.CancelSaleWithIneligibleTicket
                ? new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero)
                : null,
        };
        if (ticket.CheckedInAt is not null)
        {
            ticket.CheckedInByEmployeeId = employeeId;
        }

        List<Ticket> extraTickets = [];
        if (action == InvalidAction.RescheduleFullSlot)
        {
            extraTickets.Add(new Ticket
            {
                Id = Guid.CreateVersion7(),
                SaleId = saleId,
                RideId = ride.Id,
                TicketCode = $"AP-BLOCKING-{Guid.CreateVersion7():N}"[..32],
                UsageDate = usageDate,
                UsageTime = targetTime,
                UnitPrice = 30m,
            });
        }

        if (action == InvalidAction.CancelSaleWithIneligibleTicket)
        {
            extraTickets.Add(new Ticket
            {
                Id = Guid.CreateVersion7(),
                SaleId = saleId,
                RideId = ride.Id,
                TicketCode = $"AP-ELIGIBLE-{Guid.CreateVersion7():N}"[..32],
                UsageDate = usageDate,
                UsageTime = new TimeOnly(11, 0),
                UnitPrice = 30m,
            });
        }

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
            if (action != InvalidAction.CancelUnassignedRide)
            {
                _ = db.EmployeeRides.Add(assignment);
            }

            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            db.Tickets.AddRange(extraTickets);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        DateOnly targetDate = action == InvalidAction.RescheduleOutsideWindow
            ? parkDate.AddDays(8)
            : parkDate.AddDays(2);
        HttpResponseMessage response;
        if (action is InvalidAction.CancelWithin24Hours
            or InvalidAction.CancelUnassignedRide)
        {
            response = await client.DeleteAsync(
                new Uri($"/api/sales/{saleId}/tickets/{ticketId}", UriKind.Relative));
        }
        else if (action == InvalidAction.CancelSaleWithIneligibleTicket)
        {
            response = await client.DeleteAsync(
                new Uri($"/api/sales/{saleId}", UriKind.Relative));
        }
        else
        {
            response = await client.PostAsJsonAsync(
                $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
                new
                {
                    UsageDate = targetDate.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    UsageTime = targetTime.ToString(
                        "HH:mm:ss",
                        CultureInfo.InvariantCulture),
                });
        }

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        ProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(expectedTitle, problem.Title);
        Assert.Equal(expectedDetail, problem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Ticket storedTicket = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == ticketId);
        Assert.Null(storedTicket.DeletedAt);
        Assert.Equal(usageDate, storedTicket.UsageDate);
        Assert.Equal(usageTime, storedTicket.UsageTime);
        Assert.Equal(
            action == InvalidAction.RescheduleAlreadyRescheduled ? 1 : 0,
            storedTicket.RescheduleCount);
        Sale storedSale = await readDb.Sales
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == saleId);
        Assert.Null(storedSale.DeletedAt);
        Assert.Equal(sale.TotalAmount, storedSale.TotalAmount);
        foreach (Ticket extraTicket in extraTickets)
        {
            Ticket storedExtra = await readDb.Tickets
                .IgnoreQueryFilters()
                .SingleAsync(stored => stored.Id == extraTicket.Id);
            Assert.Null(storedExtra.DeletedAt);
        }
    }

    [Fact]
    public async Task TicketActions_RejectAnonymousAdminUnassignedAndMissingWithoutExposingData()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient anonymousClient = factory.CreateClient();
        using HttpClient adminClient = factory.CreateClient();
        using HttpClient operatorClient = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = $"BUY-AUTH-{Guid.CreateVersion7():N}"[..30],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = ride.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        DateOnly usageDate = GetParkDate().AddDays(2);
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        string ticketCode = $"AP-AUTH-{Guid.CreateVersion7():N}"[..32];
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 30m,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = ticketCode,
            UsageDate = usageDate,
            UsageTime = new TimeOnly(10, 0),
            UnitPrice = 30m,
        };
        var canceledSaleId = Guid.CreateVersion7();
        Sale canceledSale = new()
        {
            Id = canceledSaleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow.AddDays(-1),
            TotalAmount = 30m,
            DeletedAt = DateTimeOffset.UtcNow,
        };
        Ticket canceledTicket = new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = canceledSaleId,
            RideId = ride.Id,
            TicketCode = $"AP-AUTH-CANCELED-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = new TimeOnly(11, 0),
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            _ = db.Sales.Add(canceledSale);
            _ = db.Tickets.Add(canceledTicket);
            _ = await db.SaveChangesAsync();
        }

        string operatorToken = CreateTokenForRole("RideOperator", userId, employeeId);
        operatorClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", operatorToken);
        await AuthenticateAsAdminAsync(adminClient);
        var rescheduleBody = new
        {
            UsageDate = usageDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            UsageTime = "08:00:00",
        };

        // Act
        HttpResponseMessage anonymousReschedule = await anonymousClient.PostAsJsonAsync(
            $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
            rescheduleBody);
        HttpResponseMessage anonymousCancel = await anonymousClient.DeleteAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));
        HttpResponseMessage adminReschedule = await adminClient.PostAsJsonAsync(
            $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
            rescheduleBody);
        HttpResponseMessage adminCancel = await adminClient.DeleteAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));
        HttpResponseMessage missingSale = await operatorClient.PostAsJsonAsync(
            $"/api/sales/{Guid.CreateVersion7()}/tickets/{Guid.CreateVersion7()}/reschedule",
            rescheduleBody);
        HttpResponseMessage missingTicket = await operatorClient.PostAsJsonAsync(
            $"/api/sales/{saleId}/tickets/{Guid.CreateVersion7()}/reschedule",
            rescheduleBody);
        HttpResponseMessage unassignedReschedule = await operatorClient.PostAsJsonAsync(
            $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
            rescheduleBody);
        HttpResponseMessage unassignedCancel = await operatorClient.DeleteAsync(
            new Uri($"/api/sales/{saleId}/tickets/{ticketId}", UriKind.Relative));
        HttpResponseMessage unassignedSaleCancel = await operatorClient.DeleteAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));
        HttpResponseMessage canceledSaleReschedule = await operatorClient.PostAsJsonAsync(
            $"/api/sales/{canceledSaleId}/tickets/{canceledTicket.Id}/reschedule",
            rescheduleBody);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousReschedule.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousCancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminReschedule.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminCancel.StatusCode);
        ProblemDetails? missingSaleProblem = await ReadProblemAsync(
            missingSale,
            HttpStatusCode.NotFound,
            "Venta no encontrada");
        Assert.Equal("La venta no existe o fue cancelada.", missingSaleProblem.Detail);
        ProblemDetails? missingTicketProblem = await ReadProblemAsync(
            missingTicket,
            HttpStatusCode.NotFound,
            "Ticket no encontrado");
        Assert.Equal("El ticket no existe en esta venta.", missingTicketProblem.Detail);
        ProblemDetails? unassignedRescheduleProblem = await ReadProblemAsync(
            unassignedReschedule,
            HttpStatusCode.Forbidden,
            "Acceso denegado");
        Assert.Equal(
            "No tienes acceso a esta atracción.",
            unassignedRescheduleProblem.Detail);
        await AssertProblemOnlyAsync(unassignedCancel, HttpStatusCode.Forbidden);
        await AssertProblemOnlyAsync(unassignedSaleCancel, HttpStatusCode.Forbidden);
        ProblemDetails? canceledSaleProblem = await ReadProblemAsync(
            canceledSaleReschedule,
            HttpStatusCode.NotFound,
            "Venta no encontrada");
        Assert.Equal("La venta no existe o fue cancelada.", canceledSaleProblem.Detail);
        await AssertNoTicketDataAsync(anonymousReschedule, ticketCode, operatorToken);
        await AssertNoTicketDataAsync(adminReschedule, ticketCode, operatorToken);
        await AssertNoTicketDataAsync(missingSale, ticketCode, operatorToken);

        await using AetheriaParkDbContext readDb = new(_options);
        Sale storedSale = await readDb.Sales
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == saleId);
        Assert.Null(storedSale.DeletedAt);
        Assert.Equal(30m, storedSale.TotalAmount);
        Ticket storedTicket = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == ticketId);
        Assert.Null(storedTicket.DeletedAt);
        Assert.Equal(usageDate, storedTicket.UsageDate);
        Assert.Equal(new TimeOnly(10, 0), storedTicket.UsageTime);
        Assert.Equal(0, storedTicket.RescheduleCount);
    }

    private static async Task<ProblemDetails> ReadProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedTitle)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        string content = await response.Content.ReadAsStringAsync();
        ProblemDetails? problem = JsonSerializer.Deserialize<ProblemDetails>(content);
        Assert.NotNull(problem);
        Assert.Equal(expectedTitle, problem.Title);
        return problem;
    }

    private static async Task AssertProblemOnlyAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        string content = await response.Content.ReadAsStringAsync();
        Assert.Contains(
            "problem+json",
            response.Content.Headers.ContentType?.MediaType ?? string.Empty,
            StringComparison.Ordinal);
        Assert.DoesNotContain("\"ticketCode\"", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"buyer\"", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"tickets\"", content, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task AssertNoTicketDataAsync(
        HttpResponseMessage response,
        string ticketCode,
        string operatorToken)
    {
        string content = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(ticketCode, content, StringComparison.Ordinal);
        Assert.DoesNotContain(operatorToken, content, StringComparison.Ordinal);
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

    [Fact]
    public async Task GetSaleDetail_ProjectsRescheduleAndCancellationEligibility()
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
            DocumentNumber = $"BUY-ELIGIBILITY-{Guid.CreateVersion7():N}"[..30],
        };
        Ride assignedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        Ride unassignedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Montaña {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = true,
        };
        Ride deactivatedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Tren {Guid.CreateVersion7():N}",
            TicketPrice = 30m,
            IsActive = false,
        };
        RideSchedule assignedSchedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = assignedRide.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        RideSchedule unassignedSchedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = unassignedRide.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        RideSchedule deactivatedSchedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = deactivatedRide.Id,
            DayOfWeek = null,
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(20, 0),
            SlotDurationMinutes = 30,
            SlotCapacity = 10,
        };
        EmployeeRide assignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = assignedRide.Id,
        };
        EmployeeRide deactivatedAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = deactivatedRide.Id,
        };
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        var parkDate = DateOnly.FromDateTime(parkNow.DateTime);
        var within24HoursTime = new TimeOnly(
            parkNow.Hour,
            parkNow.Minute,
            parkNow.Second);
        var saleId = Guid.CreateVersion7();
        var eligibleTicketId = Guid.CreateVersion7();
        var checkedInTicketId = Guid.CreateVersion7();
        var within24HoursTicketId = Guid.CreateVersion7();
        var rescheduledTicketId = Guid.CreateVersion7();
        var unassignedTicketId = Guid.CreateVersion7();
        var deactivatedTicketId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = DateTimeOffset.UtcNow,
            TotalAmount = 180m,
        };
        Ticket eligibleTicket = CreateActionTicket(
            eligibleTicketId,
            saleId,
            assignedRide.Id,
            parkDate.AddDays(2),
            new TimeOnly(10, 0));
        Ticket checkedInTicket = CreateActionTicket(
            checkedInTicketId,
            saleId,
            assignedRide.Id,
            parkDate.AddDays(2),
            new TimeOnly(11, 0));
        checkedInTicket.CheckedInAt = DateTimeOffset.UtcNow.AddMinutes(-30);
        checkedInTicket.CheckedInByEmployeeId = employeeId;
        Ticket within24HoursTicket = CreateActionTicket(
            within24HoursTicketId,
            saleId,
            assignedRide.Id,
            parkDate.AddDays(1),
            within24HoursTime);
        Ticket rescheduledTicket = CreateActionTicket(
            rescheduledTicketId,
            saleId,
            assignedRide.Id,
            parkDate.AddDays(2),
            new TimeOnly(12, 0));
        rescheduledTicket.RescheduleCount = 1;
        Ticket unassignedTicket = CreateActionTicket(
            unassignedTicketId,
            saleId,
            unassignedRide.Id,
            parkDate.AddDays(2),
            new TimeOnly(13, 0));
        Ticket deactivatedTicket = CreateActionTicket(
            deactivatedTicketId,
            saleId,
            deactivatedRide.Id,
            parkDate.AddDays(2),
            new TimeOnly(14, 0));
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            db.Rides.AddRange(assignedRide, unassignedRide, deactivatedRide);
            db.RideSchedules.AddRange(assignedSchedule, unassignedSchedule, deactivatedSchedule);
            _ = db.EmployeeRides.Add(assignment);
            _ = db.EmployeeRides.Add(deactivatedAssignment);
            _ = db.Sales.Add(sale);
            db.Tickets.AddRange(
                eligibleTicket,
                checkedInTicket,
                within24HoursTicket,
                rescheduledTicket,
                unassignedTicket,
                deactivatedTicket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/sales/{saleId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SaleDetailResponse? detail =
            await response.Content.ReadFromJsonAsync<SaleDetailResponse>();
        Assert.NotNull(detail);
        Assert.Equal(180m, detail.TotalAmount);
        Assert.Equal(6, detail.Tickets.Count);
        SaleTicketResponse eligible = Assert.Single(
            detail.Tickets,
            ticket => ticket.Id == eligibleTicketId);
        Assert.True(eligible.CanReschedule);
        Assert.True(eligible.CanCancel);
        Assert.Equal(0, eligible.RescheduleCount);
        Assert.Null(eligible.CheckedInAt);
        SaleTicketResponse checkedIn = Assert.Single(
            detail.Tickets,
            ticket => ticket.Id == checkedInTicketId);
        Assert.False(checkedIn.CanReschedule);
        Assert.False(checkedIn.CanCancel);
        Assert.NotNull(checkedIn.CheckedInAt);
        SaleTicketResponse within24Hours = Assert.Single(
            detail.Tickets,
            ticket => ticket.Id == within24HoursTicketId);
        Assert.False(within24Hours.CanReschedule);
        Assert.False(within24Hours.CanCancel);
        SaleTicketResponse rescheduled = Assert.Single(
            detail.Tickets,
            ticket => ticket.Id == rescheduledTicketId);
        Assert.False(rescheduled.CanReschedule);
        Assert.True(rescheduled.CanCancel);
        Assert.Equal(1, rescheduled.RescheduleCount);
        SaleTicketResponse unassigned = Assert.Single(
            detail.Tickets,
            ticket => ticket.Id == unassignedTicketId);
        Assert.False(unassigned.CanReschedule);
        Assert.False(unassigned.CanCancel);
        SaleTicketResponse deactivated = Assert.Single(
            detail.Tickets,
            ticket => ticket.Id == deactivatedTicketId);
        Assert.False(deactivated.CanReschedule);
        Assert.True(deactivated.CanCancel);

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/sales",
            new
            {
                BuyerId = buyer.Id,
                Tickets = new[]
                {
                    new
                    {
                        RideId = assignedRide.Id,
                        UsageDate = parkDate.AddDays(2).ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture),
                        UsageTime = "14:00:00",
                    },
                },
            });

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        SaleResponse? created = await createResponse.Content.ReadFromJsonAsync<SaleResponse>();
        Assert.NotNull(created);
        SaleTicketResponse createdTicket = Assert.Single(created.Tickets);
        Assert.True(createdTicket.CanReschedule);
        Assert.True(createdTicket.CanCancel);
        Assert.Equal(0, createdTicket.RescheduleCount);
        Assert.Null(createdTicket.CheckedInAt);
    }

    private static Ticket CreateActionTicket(
        Guid ticketId,
        Guid saleId,
        Guid rideId,
        DateOnly usageDate,
        TimeOnly usageTime) =>
        new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = rideId,
            TicketCode = $"AP-ELIGIBLE-{Guid.CreateVersion7():N}"[..32],
            UsageDate = usageDate,
            UsageTime = usageTime,
            UnitPrice = 30m,
        };

    private static DateOnly GetParkDate()
    {
        DateTimeOffset parkNow = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"));
        return DateOnly.FromDateTime(parkNow.DateTime);
    }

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
}
