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
public sealed class SaleTicketActionEndpointsTests(PostgreSqlFixture fixture)
    : IAsyncLifetime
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
