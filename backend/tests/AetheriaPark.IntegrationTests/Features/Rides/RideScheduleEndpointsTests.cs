using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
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

    public async Task InitializeAsync()
    {
        await using AetheriaParkDbContext db = new(_options);
        _ = await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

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

    private sealed record RideScheduleResponse(
        Guid Id,
        Guid RideId,
        short? DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime,
        int SlotDurationMinutes,
        int SlotCapacity);
}
