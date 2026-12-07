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
using Microsoft.EntityFrameworkCore;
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
