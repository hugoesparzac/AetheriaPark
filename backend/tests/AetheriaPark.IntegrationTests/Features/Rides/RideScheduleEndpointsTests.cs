using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Business.Common;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.IntegrationTests.Features.Rides;

[Collection(PostgreSqlCollection.Name)]
public sealed class RideScheduleEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task PostSchedule_RideOperatorAssignedRide_PersistsWithActorAudit()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            _ = db.Rides.Add(ride);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            new
            {
                DayOfWeek = (short)1,
                StartTime = "10:00:00",
                EndTime = "12:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        RideScheduleResponse? created =
            await response.Content.ReadFromJsonAsync<RideScheduleResponse>();
        Assert.NotNull(created);
        Assert.Equal(rideId, created.RideId);
        Assert.Equal((short)1, created.DayOfWeek);
        Assert.Equal(new TimeOnly(10, 0), created.StartTime);
        Assert.Equal(new TimeOnly(12, 0), created.EndTime);
        Assert.Equal(30, created.SlotDurationMinutes);
        Assert.Equal(20, created.SlotCapacity);
        await using AetheriaParkDbContext dbAssert = new(_options);
        RideSchedule persisted = await dbAssert.RideSchedules
            .SingleAsync(schedule => schedule.Id == created.Id);
        Assert.Equal(rideId, persisted.RideId);
        Assert.Equal(userId, persisted.CreatedBy);
        Assert.Null(persisted.DeletedAt);
    }

    [Fact]
    public async Task CreateSchedule_InvalidWindow_Returns400SpanishAndLeavesSchedules()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            _ = db.Rides.Add(ride);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            new
            {
                DayOfWeek = (short)1,
                StartTime = "11:00:00",
                EndTime = "10:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(
            "La hora de cierre debe ser posterior a la hora de apertura.",
            problem.Errors["EndTime"]);
        await using AetheriaParkDbContext dbAssert = new(_options);
        Assert.Equal(0, await dbAssert.RideSchedules.CountAsync());
    }

    [Fact]
    public async Task CreateSchedule_OverlappingWindow_Returns409SpanishAndLeavesSchedules()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            RideSchedule schedule = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            new
            {
                DayOfWeek = (short)1,
                StartTime = "11:00:00",
                EndTime = "13:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Horario superpuesto", problem.Title);
        Assert.Equal(
            "La franja se superpone con otro horario activo de la atracción.",
            problem.Detail);
        await using AetheriaParkDbContext dbAssert = new(_options);
        Assert.Equal(1, await dbAssert.RideSchedules.CountAsync());
    }

    [Fact]
    public async Task PutSchedule_RideOperatorAssignedRide_PersistsWithActorAudit()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        Guid scheduleId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            RideSchedule schedule = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
            scheduleId = schedule.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/rides/{rideId}/schedules/{scheduleId}",
            new
            {
                DayOfWeek = (short)2,
                StartTime = "15:00:00",
                EndTime = "17:00:00",
                SlotDurationMinutes = 60,
                SlotCapacity = 40,
            });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        RideScheduleResponse? updated =
            await response.Content.ReadFromJsonAsync<RideScheduleResponse>();
        Assert.NotNull(updated);
        Assert.Equal((short)2, updated.DayOfWeek);
        Assert.Equal(new TimeOnly(15, 0), updated.StartTime);
        Assert.Equal(60, updated.SlotDurationMinutes);
        await using AetheriaParkDbContext dbAssert = new(_options);
        RideSchedule persisted = await dbAssert.RideSchedules
            .SingleAsync(schedule => schedule.Id == scheduleId);
        Assert.Equal((short)2, persisted.DayOfWeek);
        Assert.Equal(new TimeOnly(17, 0), persisted.EndTime);
        Assert.Equal(40, persisted.SlotCapacity);
        Assert.Equal(userId, persisted.UpdatedBy);
    }

    [Fact]
    public async Task PutSchedule_UnknownSchedule_Returns404SpanishProblem()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            _ = db.Rides.Add(ride);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/rides/{rideId}/schedules/{Guid.CreateVersion7()}",
            new
            {
                DayOfWeek = (short)1,
                StartTime = "10:00:00",
                EndTime = "11:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Franja no encontrada", problem.Title);
        Assert.Equal("La franja no existe.", problem.Detail);
    }

    [Fact]
    public async Task DeleteSchedule_SoftDeletesAndWindowReusable()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        Guid scheduleId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            RideSchedule schedule = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
            scheduleId = schedule.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri(
                $"/api/rides/{rideId}/schedules/{scheduleId}",
                UriKind.Relative));
        HttpResponseMessage recreateResponse = await client.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            new
            {
                DayOfWeek = (short)1,
                StartTime = "10:00:00",
                EndTime = "12:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Created, recreateResponse.StatusCode);
        await using AetheriaParkDbContext dbAssert = new(_options);
        RideSchedule removed = await dbAssert.RideSchedules
            .IgnoreQueryFilters()
            .SingleAsync(schedule => schedule.Id == scheduleId);
        Assert.NotNull(removed.DeletedAt);
        Assert.Equal(userId, removed.UpdatedBy);
        Assert.Equal(1, await dbAssert.RideSchedules.CountAsync());
    }

    [Fact]
    public async Task GetSchedules_RideOperatorAssignedRide_ReturnsActiveSchedules()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        Guid activeScheduleId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            Ride otherRide = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Carrusel",
                TicketPrice = 80m,
                IsActive = true,
            };
            RideSchedule active = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            RideSchedule removed = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 2,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
                DeletedAt = DateTimeOffset.UtcNow,
            };
            RideSchedule foreign = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = otherRide.Id,
                DayOfWeek = 3,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            db.Rides.AddRange(ride, otherRide);
            db.RideSchedules.AddRange(active, removed, foreign);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
            activeScheduleId = active.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/rides/{rideId}/schedules", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        RideScheduleResponse[]? schedules =
            await response.Content.ReadFromJsonAsync<RideScheduleResponse[]>();
        Assert.NotNull(schedules);
        RideScheduleResponse schedule = Assert.Single(schedules);
        Assert.Equal(activeScheduleId, schedule.Id);
        Assert.Equal(rideId, schedule.RideId);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task ScheduleEndpoints_RideOperatorUnassignedRide_Return403(string method)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        Guid scheduleId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            RideSchedule schedule = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
            scheduleId = schedule.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        string path = method is "GET" or "POST"
            ? $"/api/rides/{rideId}/schedules"
            : $"/api/rides/{rideId}/schedules/{scheduleId}";
        using HttpRequestMessage request = new(
            new HttpMethod(method),
            new Uri(path, UriKind.Relative));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                DayOfWeek = (short)2,
                StartTime = "15:00:00",
                EndTime = "17:00:00",
                SlotDurationMinutes = 60,
                SlotCapacity = 40,
            });
        }

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using AetheriaParkDbContext dbAssert = new(_options);
        RideSchedule persisted = await dbAssert.RideSchedules.SingleAsync();
        Assert.Equal((short)1, persisted.DayOfWeek);
        Assert.Equal(new TimeOnly(10, 0), persisted.StartTime);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task ScheduleEndpoints_Unauthenticated_Return401(string method)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        Guid rideId;
        Guid scheduleId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            RideSchedule schedule = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            _ = db.Rides.Add(ride);
            _ = db.RideSchedules.Add(schedule);
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
            scheduleId = schedule.Id;
        }

        string path = method is "GET" or "POST"
            ? $"/api/rides/{rideId}/schedules"
            : $"/api/rides/{rideId}/schedules/{scheduleId}";
        using HttpRequestMessage request = new(
            new HttpMethod(method),
            new Uri(path, UriKind.Relative));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                DayOfWeek = (short)1,
                StartTime = "10:00:00",
                EndTime = "12:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });
        }

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await using AetheriaParkDbContext dbAssert = new(_options);
        Assert.Equal(1, await dbAssert.RideSchedules.CountAsync());
    }

    [Fact]
    public async Task ScheduleEndpoints_AdminAnyRide_Succeeds()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        Guid rideId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            _ = db.Rides.Add(ride);
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            new
            {
                DayOfWeek = (short)1,
                StartTime = "10:00:00",
                EndTime = "12:00:00",
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri($"/api/rides/{rideId}/schedules", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        RideScheduleResponse[]? schedules =
            await listResponse.Content.ReadFromJsonAsync<RideScheduleResponse[]>();
        Assert.NotNull(schedules);
        _ = Assert.Single(schedules);
    }

    [Fact]
    public async Task PostSchedule_ConcurrentOverlappingWindows_PersistsSingleSchedule()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient firstClient = factory.CreateClient();
        using HttpClient secondClient = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid rideId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            _ = db.Rides.Add(ride);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = ride.Id,
            });
            _ = await db.SaveChangesAsync();
            rideId = ride.Id;
        }

        string token = CreateTokenForRole("RideOperator", userId, employeeId);
        firstClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token);
        secondClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token);
        var body = new
        {
            DayOfWeek = (short)1,
            StartTime = "10:00:00",
            EndTime = "12:00:00",
            SlotDurationMinutes = 30,
            SlotCapacity = 20,
        };

        // Act
        Task<HttpResponseMessage> firstRequest = firstClient.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            body);
        Task<HttpResponseMessage> secondRequest = secondClient.PostAsJsonAsync(
            $"/api/rides/{rideId}/schedules",
            body);
        HttpResponseMessage[] responses = await Task.WhenAll(firstRequest, secondRequest);

        // Assert
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        await using AetheriaParkDbContext dbAssert = new(_options);
        Assert.Equal(1, await dbAssert.RideSchedules.CountAsync());
        foreach (HttpResponseMessage response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task RideScheduleRepository_TranslatesConcurrencyConflict_ToUpdateConflict()
    {
        // Arrange
        Guid scheduleId;
        Guid rideId;
        await using (AetheriaParkDbContext seedDb = new(_options))
        {
            Ride ride = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                TicketPrice = 150m,
                IsActive = true,
            };
            RideSchedule schedule = new()
            {
                Id = Guid.CreateVersion7(),
                RideId = ride.Id,
                DayOfWeek = 1,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(12, 0),
                SlotDurationMinutes = 30,
                SlotCapacity = 20,
            };
            _ = seedDb.Rides.Add(ride);
            _ = seedDb.RideSchedules.Add(schedule);
            _ = await seedDb.SaveChangesAsync();
            scheduleId = schedule.Id;
            rideId = ride.Id;
        }

        await using AetheriaParkDbContext firstDb = new(_options);
        await using AetheriaParkDbContext secondDb = new(_options);
        RideScheduleRepository firstRepository = new(firstDb);
        RideScheduleRepository secondRepository = new(secondDb);
        RideSchedule first = await firstRepository.FindByIdAsync(
            scheduleId,
            rideId,
            CancellationToken.None)
            ?? throw new InvalidOperationException("Schedule was not seeded.");
        RideSchedule second = await secondRepository.FindByIdAsync(
            scheduleId,
            rideId,
            CancellationToken.None)
            ?? throw new InvalidOperationException("Schedule was not seeded.");
        first.SlotCapacity = 30;
        second.SlotCapacity = 40;

        // Act
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        Func<Task> act = () => secondRepository.SaveChangesAsync(CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<RideScheduleUpdateConflictException>(act);
    }

    private Task<(Guid UserId, Guid EmployeeId)> CreateRideOperatorUserAsync() =>
        CreateUserAsync(EmployeeRole.RideOperator);

    private Task<(Guid UserId, Guid EmployeeId)> CreateAdminUserAsync() =>
        CreateUserAsync(EmployeeRole.Admin);

    private async Task<(Guid UserId, Guid EmployeeId)> CreateUserAsync(EmployeeRole role)
    {
        string suffix = Guid.CreateVersion7().ToString("N")[..20];
        await using AetheriaParkDbContext db = new(_options);
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = $"EMP-{suffix}",
            Email = $"{suffix}@example.com",
            Phone = null,
            Role = role,
        };
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            Employee = employee,
            Username = $"user-{suffix}",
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

    private sealed record RideScheduleResponse(
        Guid Id,
        Guid RideId,
        short? DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        int SlotDurationMinutes,
        int SlotCapacity);
}
