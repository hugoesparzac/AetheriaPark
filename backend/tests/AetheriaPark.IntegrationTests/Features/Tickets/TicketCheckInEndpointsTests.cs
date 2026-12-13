using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Business.Features.Tickets;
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

namespace AetheriaPark.IntegrationTests.Features.Tickets;

[Collection(PostgreSqlCollection.Name)]
public sealed class TicketCheckInEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    public enum InvalidCheckIn
    {
        AlreadyCheckedIn,
        WrongStation,
        DeactivatedRide,
        WrongDate,
        BeforeSlotStart,
        AfterSlotEnd,
        MissingSchedule,
        UnassignedStation,
        TicketRideUnassigned,
        NonexistentCode,
        CanceledTicket,
        CanceledSale,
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
    public async Task GetCheckInRides_ReturnsOnlyActiveAssignedRides()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Ride carousel = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25m,
            IsActive = true,
        };
        Ride rollerCoaster = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 30m,
            IsActive = true,
        };
        Ride inactiveAssigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tobogán",
            TicketPrice = 20m,
            IsActive = false,
        };
        Ride activeUnassigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 15m,
            IsActive = true,
        };
        Ride removedAssignmentRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 18m,
            IsActive = true,
        };
        EmployeeRide removedAssignment = CreateAssignment(
            employeeId,
            removedAssignmentRide.Id);
        removedAssignment.DeletedAt =
            new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Rides.AddRange(
                carousel,
                rollerCoaster,
                inactiveAssigned,
                activeUnassigned,
                removedAssignmentRide);
            db.EmployeeRides.AddRange(
                CreateAssignment(employeeId, carousel.Id),
                CreateAssignment(employeeId, rollerCoaster.Id),
                CreateAssignment(employeeId, inactiveAssigned.Id),
                removedAssignment);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/tickets/check-in/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        TicketCheckInRideResponse[]? rides =
            await response.Content.ReadFromJsonAsync<TicketCheckInRideResponse[]>();
        Assert.NotNull(rides);
        Assert.Equal([carousel.Id, rollerCoaster.Id], rides.Select(ride => ride.Id));
        Assert.Equal(["Carrusel", "Montaña Rusa"], rides.Select(ride => ride.Name));
    }

    [Fact]
    public async Task GetCheckInRides_ReturnsEmptyWithoutActiveAssignments()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/tickets/check-in/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        TicketCheckInRideResponse[]? rides =
            await response.Content.ReadFromJsonAsync<TicketCheckInRideResponse[]>();
        Assert.NotNull(rides);
        Assert.Empty(rides);
    }

    [Fact]
    public async Task CheckInEndpoint_MarksTicketReturnsBuyerDetailsAfterSoftDeleteAndLocksRescheduleAndCancel()
    {
        // Arrange
        DateTimeOffset utcNow = new(2026, 12, 12, 18, 5, 0, TimeSpan.Zero);
        await using AetheriaParkWebApplicationFactory factory = CreateFactory(utcNow);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-CHECKIN-001",
            DeletedAt = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero),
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
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        string ticketCode =
            $"AP-CHECKIN-{Guid.CreateVersion7():N}".ToUpperInvariant()[..20];
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 30m,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = ticketCode,
            UsageDate = new DateOnly(2026, 12, 12),
            UsageTime = new TimeOnly(12, 0),
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(CreateAssignment(employeeId, ride.Id));
            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = ride.Id,
                TicketCode = $"  {ticketCode}  ",
            });

        // Assert
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        TicketCheckInResponse? checkedIn =
            await response.Content.ReadFromJsonAsync<TicketCheckInResponse>();
        Assert.NotNull(checkedIn);
        Assert.Equal(ticketId, checkedIn.TicketId);
        Assert.Equal(ticketCode, checkedIn.TicketCode);
        Assert.Equal(ride.Id, checkedIn.RideId);
        Assert.Equal(ride.Name, checkedIn.RideName);
        Assert.Equal(new DateOnly(2026, 12, 12), checkedIn.UsageDate);
        Assert.Equal(new TimeOnly(12, 0), checkedIn.UsageTime);
        Assert.Equal("Ada", checkedIn.BuyerFirstName);
        Assert.Equal("Lovelace", checkedIn.BuyerLastName);
        Assert.Equal("BUY-CHECKIN-001", checkedIn.BuyerDocumentNumber);
        Assert.Equal(utcNow, checkedIn.CheckedInAt);

        await using (AetheriaParkDbContext readDb = new(_options))
        {
            Ticket storedTicket = await readDb.Tickets
                .IgnoreQueryFilters()
                .SingleAsync(stored => stored.Id == ticketId);
            Assert.Equal(utcNow, storedTicket.CheckedInAt);
            Assert.Equal(employeeId, storedTicket.CheckedInByEmployeeId);
            Assert.NotNull(storedTicket.UpdatedAt);
        }

        using HttpResponseMessage rescheduleResponse = await client.PostAsJsonAsync(
            new Uri(
                $"/api/sales/{saleId}/tickets/{ticketId}/reschedule",
                UriKind.Relative),
            new
            {
                UsageDate = "2026-12-13",
                UsageTime = "08:00:00",
            });
        Assert.Equal(HttpStatusCode.Conflict, rescheduleResponse.StatusCode);
        ProblemDetails? rescheduleProblem =
            await rescheduleResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(rescheduleProblem);
        Assert.Equal(
            "El ticket ya fue utilizado y no puede reprogramarse.",
            rescheduleProblem.Detail);

        using HttpResponseMessage cancelResponse = await client.DeleteAsync(
            new Uri($"/api/sales/{saleId}/tickets/{ticketId}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Conflict, cancelResponse.StatusCode);
        ProblemDetails? cancelProblem =
            await cancelResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(cancelProblem);
        Assert.Equal(
            "El ticket ya fue utilizado y no puede cancelarse.",
            cancelProblem.Detail);
    }

    [Theory]
    [InlineData(
        InvalidCheckIn.AlreadyCheckedIn,
        HttpStatusCode.Conflict,
        "El ticket ya fue utilizado.")]
    [InlineData(
        InvalidCheckIn.WrongStation,
        HttpStatusCode.Conflict,
        "El ticket pertenece a otra atracción.")]
    [InlineData(
        InvalidCheckIn.DeactivatedRide,
        HttpStatusCode.BadRequest,
        "La atracción no está disponible.")]
    [InlineData(
        InvalidCheckIn.WrongDate,
        HttpStatusCode.Conflict,
        "El ticket no corresponde a la fecha actual del parque.")]
    [InlineData(
        InvalidCheckIn.BeforeSlotStart,
        HttpStatusCode.Conflict,
        "El turno del ticket aún no ha comenzado.")]
    [InlineData(
        InvalidCheckIn.AfterSlotEnd,
        HttpStatusCode.Conflict,
        "El turno del ticket ya terminó.")]
    [InlineData(
        InvalidCheckIn.MissingSchedule,
        HttpStatusCode.Conflict,
        "El ticket no tiene una franja activa para su horario.")]
    [InlineData(
        InvalidCheckIn.UnassignedStation,
        HttpStatusCode.Forbidden,
        "No tienes acceso a esta atracción.")]
    [InlineData(
        InvalidCheckIn.TicketRideUnassigned,
        HttpStatusCode.Forbidden,
        "No tienes acceso a esta atracción.")]
    [InlineData(
        InvalidCheckIn.NonexistentCode,
        HttpStatusCode.NotFound,
        "El ticket no existe o fue cancelado.")]
    [InlineData(
        InvalidCheckIn.CanceledTicket,
        HttpStatusCode.NotFound,
        "El ticket no existe o fue cancelado.")]
    [InlineData(
        InvalidCheckIn.CanceledSale,
        HttpStatusCode.NotFound,
        "El ticket no existe o fue cancelado.")]
    public async Task CheckInEndpoint_RejectsInvalidTicketsWithSpanishProblemsAndLeavesStateUnchanged(
        InvalidCheckIn action,
        HttpStatusCode expectedStatus,
        string expectedDetail)
    {
        // Arrange
        DateTimeOffset utcNow = new(2026, 12, 12, 18, 5, 0, TimeSpan.Zero);
        await using AetheriaParkWebApplicationFactory factory = CreateFactory(utcNow);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = $"BUY-INVALID-{Guid.CreateVersion7():N}"[..28],
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Carrusel {Guid.CreateVersion7():N}"[..40],
            TicketPrice = 30m,
            IsActive = action != InvalidCheckIn.DeactivatedRide,
        };
        Ride otherRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = $"Montaña {Guid.CreateVersion7():N}"[..40],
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
        DateOnly usageDate = action == InvalidCheckIn.WrongDate
            ? new DateOnly(2026, 12, 11)
            : new DateOnly(2026, 12, 12);
        TimeOnly usageTime = action switch
        {
            InvalidCheckIn.BeforeSlotStart => new TimeOnly(12, 30),
            InvalidCheckIn.AfterSlotEnd => new TimeOnly(11, 30),
            _ => new TimeOnly(12, 0),
        };
        DateTimeOffset? originalCheckedInAt =
            action == InvalidCheckIn.AlreadyCheckedIn
                ? new DateTimeOffset(2026, 12, 12, 17, 50, 0, TimeSpan.Zero)
                : null;
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        string ticketCode =
            $"AP-INVALID-{Guid.CreateVersion7():N}".ToUpperInvariant()[..24];
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 30m,
            DeletedAt = action == InvalidCheckIn.CanceledSale
                ? new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero)
                : null,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = ticketCode,
            UsageDate = usageDate,
            UsageTime = usageTime,
            UnitPrice = 30m,
            CheckedInAt = originalCheckedInAt,
            CheckedInByEmployeeId = originalCheckedInAt is null ? null : employeeId,
            DeletedAt = action == InvalidCheckIn.CanceledTicket
                ? new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero)
                : null,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            db.Rides.AddRange(ride, otherRide);
            if (action != InvalidCheckIn.MissingSchedule)
            {
                _ = db.RideSchedules.Add(schedule);
            }

            if (action is InvalidCheckIn.WrongStation
                or InvalidCheckIn.TicketRideUnassigned)
            {
                _ = db.EmployeeRides.Add(CreateAssignment(employeeId, otherRide.Id));
            }

            if (action is not InvalidCheckIn.UnassignedStation
                and not InvalidCheckIn.TicketRideUnassigned)
            {
                _ = db.EmployeeRides.Add(CreateAssignment(employeeId, ride.Id));
            }

            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        Guid requestedRideId = action is InvalidCheckIn.WrongStation
            or InvalidCheckIn.TicketRideUnassigned
            ? otherRide.Id
            : ride.Id;
        string requestedCode = action == InvalidCheckIn.NonexistentCode
            ? "AP-NOTFOUND-0000000000"
            : ticketCode;

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = requestedRideId,
                TicketCode = requestedCode,
            });

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        ProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(expectedDetail, problem.Detail);

        await using AetheriaParkDbContext readDb = new(_options);
        Ticket storedTicket = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == ticketId);
        Assert.Equal(originalCheckedInAt, storedTicket.CheckedInAt);
        Assert.Equal(
            originalCheckedInAt is null ? null : employeeId,
            storedTicket.CheckedInByEmployeeId);
        Assert.Equal(ticket.DeletedAt, storedTicket.DeletedAt);
        Sale storedSale = await readDb.Sales
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == saleId);
        Assert.Equal(sale.DeletedAt, storedSale.DeletedAt);
    }

    [Fact]
    public async Task CheckInEndpoint_ConcurrentSameTicketYieldsOneSuccessAndOneConflict()
    {
        // Arrange
        DateTimeOffset utcNow = new(2026, 12, 12, 18, 5, 0, TimeSpan.Zero);
        await using AetheriaParkWebApplicationFactory factory = CreateFactory(utcNow);
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = $"BUY-CONCURRENT-{Guid.CreateVersion7():N}"[..28],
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
        var saleId = Guid.CreateVersion7();
        var ticketId = Guid.CreateVersion7();
        string ticketCode =
            $"AP-CONCURRENT-{Guid.CreateVersion7():N}".ToUpperInvariant()[..24];
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = employeeId,
            SaleDate = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 30m,
        };
        Ticket ticket = new()
        {
            Id = ticketId,
            SaleId = saleId,
            RideId = ride.Id,
            TicketCode = ticketCode,
            UsageDate = new DateOnly(2026, 12, 12),
            UsageTime = new TimeOnly(12, 0),
            UnitPrice = 30m,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(CreateAssignment(employeeId, ride.Id));
            _ = db.Sales.Add(sale);
            _ = db.Tickets.Add(ticket);
            _ = await db.SaveChangesAsync();
        }

        string token = CreateTokenForRole("RideOperator", userId, employeeId);
        var body = new
        {
            RideId = ride.Id,
            TicketCode = ticketCode,
        };
        TaskCompletionSource startBarrier = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<(HttpStatusCode Status, ProblemDetails? Problem)> CheckInAsync()
        {
            using HttpClient requestClient = factory.CreateClient();
            requestClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
            await startBarrier.Task;
            using HttpResponseMessage response = await requestClient.PostAsJsonAsync(
                new Uri("/api/tickets/check-in", UriKind.Relative),
                body);
            ProblemDetails? problem = response.StatusCode == HttpStatusCode.OK
                ? null
                : await response.Content.ReadFromJsonAsync<ProblemDetails>();
            return (response.StatusCode, problem);
        }

        // Act
        Task<(HttpStatusCode Status, ProblemDetails? Problem)> firstCheckIn = CheckInAsync();
        Task<(HttpStatusCode Status, ProblemDetails? Problem)> secondCheckIn = CheckInAsync();
        startBarrier.SetResult();
        (HttpStatusCode Status, ProblemDetails? Problem)[] results = await Task.WhenAll(
            firstCheckIn,
            secondCheckIn);

        // Assert
        Assert.Equal(1, results.Count(result => result.Status == HttpStatusCode.OK));
        (HttpStatusCode Status, ProblemDetails? Problem) rejected =
            Assert.Single(
                results,
                result => result.Status == HttpStatusCode.Conflict);
        Assert.NotNull(rejected.Problem);
        Assert.NotNull(rejected.Problem.Detail);
        string[] allowedDetails =
        [
            "El ticket ya fue utilizado.",
            "El ticket fue modificado por otro usuario. Intenta nuevamente.",
        ];
        Assert.Contains(rejected.Problem.Detail, allowedDetails);

        await using AetheriaParkDbContext readDb = new(_options);
        Ticket storedTicket = await readDb.Tickets
            .IgnoreQueryFilters()
            .SingleAsync(stored => stored.Id == ticketId);
        Assert.Equal(utcNow, storedTicket.CheckedInAt);
        Assert.Equal(employeeId, storedTicket.CheckedInByEmployeeId);
    }

    [Fact]
    public async Task CheckInEndpoints_RequireRideOperatorRole()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage guestRidesResponse = await client.GetAsync(
            new Uri("/api/tickets/check-in/rides", UriKind.Relative));
        HttpResponseMessage guestCheckInResponse = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = Guid.CreateVersion7(),
                TicketCode = "AP-GUEST-000000000000",
            });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, guestRidesResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, guestCheckInResponse.StatusCode);

        (Guid userId, Guid employeeId) = await CreateUserAsync(EmployeeRole.Admin);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));

        // Act
        HttpResponseMessage adminRidesResponse = await client.GetAsync(
            new Uri("/api/tickets/check-in/rides", UriKind.Relative));
        HttpResponseMessage adminCheckInResponse = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = Guid.CreateVersion7(),
                TicketCode = "AP-ADMIN-000000000000",
            });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, adminRidesResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminCheckInResponse.StatusCode);
    }

    [Fact]
    public async Task CheckInEndpoint_RejectsInvalidPayloads()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage missingRideResponse = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = Guid.Empty,
                TicketCode = "AP-20261212-AAAAAAAA",
            });
        HttpResponseMessage blankCodeResponse = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = Guid.CreateVersion7(),
                TicketCode = "   ",
            });
        HttpResponseMessage overlongCodeResponse = await client.PostAsJsonAsync(
            new Uri("/api/tickets/check-in", UriKind.Relative),
            new
            {
                RideId = Guid.CreateVersion7(),
                TicketCode = new string('A', 33),
            });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, missingRideResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, blankCodeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overlongCodeResponse.StatusCode);
        string missingRideBody = await missingRideResponse.Content.ReadAsStringAsync();
        string blankCodeBody = await blankCodeResponse.Content.ReadAsStringAsync();
        string overlongCodeBody = await overlongCodeResponse.Content.ReadAsStringAsync();
        Assert.Contains("Selecciona una atracción.", missingRideBody, StringComparison.Ordinal);
        Assert.Contains("Ingresa el código del ticket.", blankCodeBody, StringComparison.Ordinal);
        Assert.Contains(
            "El código del ticket no debe superar 32 caracteres.",
            overlongCodeBody,
            StringComparison.Ordinal);
    }

    private AetheriaParkWebApplicationFactory CreateFactory(DateTimeOffset utcNow) =>
        new(
            fixture,
            services =>
            {
                _ = services.RemoveAll<TimeProvider>();
                _ = services.AddSingleton<TimeProvider>(new FixedTimeProvider(utcNow));
            });

    private static EmployeeRide CreateAssignment(Guid employeeId, Guid rideId) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = rideId,
        };

    private async Task<(Guid UserId, Guid EmployeeId)> CreateRideOperatorUserAsync() =>
        await CreateUserAsync(EmployeeRole.RideOperator);

    private async Task<(Guid UserId, Guid EmployeeId)> CreateUserAsync(EmployeeRole role)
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
            Role = role,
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

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
