using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Business.Features.Tickets;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.IntegrationTests.Features.Tickets;

[Collection(PostgreSqlCollection.Name)]
public sealed class TicketCheckInEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Rides.AddRange(
                carousel,
                rollerCoaster,
                inactiveAssigned,
                activeUnassigned);
            db.EmployeeRides.AddRange(
                CreateAssignment(employeeId, carousel.Id),
                CreateAssignment(employeeId, rollerCoaster.Id),
                CreateAssignment(employeeId, inactiveAssigned.Id));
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

    private static EmployeeRide CreateAssignment(Guid employeeId, Guid rideId) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = rideId,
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
}
