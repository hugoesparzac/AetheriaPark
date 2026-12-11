using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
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
public sealed class SalesHistoryEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task GetSales_ReturnsPagedOperatorScopedSalesNewestFirst()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        (_, Guid otherEmployeeId) = await CreateRideOperatorUserAsync();
        Buyer firstBuyer = CreateBuyer("Ada", "Lovelace", "DOC-HISTORY-001");
        Buyer secondBuyer = CreateBuyer("Grace", "Hopper", "DOC-HISTORY-002");
        Ride assignedRide = CreateRide("Carrusel");
        Ride unassignedRide = CreateRide("Montaña Rusa");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Sale ownSale = CreateSale(employeeId, firstBuyer.Id, now.AddHours(-1), 30m);
        Sale assignedRideSale = CreateSale(otherEmployeeId, secondBuyer.Id, now.AddHours(-2), 40m);
        Sale unrelatedSale = CreateSale(otherEmployeeId, firstBuyer.Id, now.AddHours(-3), 50m);
        Sale canceledSale = CreateSale(employeeId, secondBuyer.Id, now.AddHours(-4), 60m);
        canceledSale.DeletedAt = now;
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Buyers.AddRange(firstBuyer, secondBuyer);
            db.Rides.AddRange(assignedRide, unassignedRide);
            db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = assignedRide.Id,
            });
            db.Sales.AddRange(ownSale, assignedRideSale, unrelatedSale, canceledSale);
            db.Tickets.AddRange(
                CreateTicket(ownSale.Id, unassignedRide.Id, "AP-HISTORY-OWN"),
                CreateTicket(assignedRideSale.Id, assignedRide.Id, "AP-HISTORY-ASSIGNED"),
                CreateTicket(unrelatedSale.Id, unassignedRide.Id, "AP-HISTORY-UNRELATED"),
                CreateTicket(canceledSale.Id, assignedRide.Id, "AP-HISTORY-CANCELED"));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/sales?page=1&pageSize=10", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PagedResult<SaleListItemResponse>? page =
            await response.Content.ReadFromJsonAsync<PagedResult<SaleListItemResponse>>();
        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.Equal(10, page.PageSize);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(1, page.TotalPages);
        Assert.Collection(
            page.Items,
            item =>
            {
                Assert.Equal(ownSale.Id, item.Id);
                Assert.Equal("Ada Lovelace", item.BuyerFullName);
                Assert.Equal("DOC-HISTORY-001", item.BuyerDocumentNumber);
                Assert.Equal(30m, item.TotalAmount);
                Assert.Equal(1, item.TicketCount);
            },
            item =>
            {
                Assert.Equal(assignedRideSale.Id, item.Id);
                Assert.Equal("Grace Hopper", item.BuyerFullName);
                Assert.Equal("DOC-HISTORY-002", item.BuyerDocumentNumber);
                Assert.Equal(40m, item.TotalAmount);
                Assert.Equal(1, item.TicketCount);
            });
    }

    [Theory]
    [InlineData("  AP-20261211-AAAA1111  ", "Ada Lovelace")]
    [InlineData("lovel", "Ada Lovelace")]
    [InlineData("ada lovelace", "Ada Lovelace")]
    [InlineData("CC-SEARCH", "Grace Hopper")]
    [InlineData("NO-MATCH", null)]
    public async Task GetSales_FiltersByTicketCodeBuyerNameOrDocument(
        string search,
        string? expectedBuyerName)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer firstBuyer = CreateBuyer("Ada", "Lovelace", "DOC-SEARCH-001");
        Buyer secondBuyer = CreateBuyer("Grace", "Hopper", "CC-SEARCH-002");
        Ride ride = CreateRide("Carrusel");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Sale firstSale = CreateSale(employeeId, firstBuyer.Id, now.AddHours(-1), 20m);
        Sale secondSale = CreateSale(employeeId, secondBuyer.Id, now.AddHours(-2), 30m);
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Buyers.AddRange(firstBuyer, secondBuyer);
            _ = db.Rides.Add(ride);
            db.Sales.AddRange(firstSale, secondSale);
            db.Tickets.AddRange(
                CreateTicket(firstSale.Id, ride.Id, "AP-20261211-AAAA1111"),
                CreateTicket(secondSale.Id, ride.Id, "AP-20261211-BBBB2222"));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri(
                $"/api/sales?page=1&pageSize=10&search={Uri.EscapeDataString(search)}",
                UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PagedResult<SaleListItemResponse>? page =
            await response.Content.ReadFromJsonAsync<PagedResult<SaleListItemResponse>>();
        Assert.NotNull(page);
        if (expectedBuyerName is null)
        {
            Assert.Empty(page.Items);
            Assert.Equal(0, page.TotalCount);
        }
        else
        {
            SaleListItemResponse item = Assert.Single(page.Items);
            Assert.Equal(expectedBuyerName, item.BuyerFullName);
            Assert.Equal(1, page.TotalCount);
        }
    }

    [Theory]
    [InlineData(0, 10, "La página debe ser mayor o igual a 1.")]
    [InlineData(1, 25, "El tamaño de página debe ser 10, 30 o 100.")]
    public async Task GetSales_RejectsInvalidPaginationInSpanish(
        int page,
        int pageSize,
        string expectedMessage)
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
            new Uri($"/api/sales?page={page}&pageSize={pageSize}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        Assert.Contains(
            problem.Errors.SelectMany(entry => entry.Value),
            message => message == expectedMessage);
    }

    [Fact]
    public async Task GetSales_RejectsOversizedSearchInSpanish()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        string search = new('a', 256);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri(
                $"/api/sales?page=1&pageSize=10&search={Uri.EscapeDataString(search)}",
                UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        Assert.Contains(
            problem.Errors.SelectMany(entry => entry.Value),
            message => message == "La búsqueda no debe superar 255 caracteres.");
    }

    private static Buyer CreateBuyer(string firstName, string lastName, string documentNumber) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = firstName,
            LastName = lastName,
            DocumentNumber = documentNumber,
            Email = $"{documentNumber}@example.com",
        };

    private static Ride CreateRide(string name) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            TicketPrice = 10m,
            IsActive = true,
        };

    private static Sale CreateSale(
        Guid employeeId,
        Guid buyerId,
        DateTimeOffset saleDate,
        decimal totalAmount) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            BuyerId = buyerId,
            EmployeeId = employeeId,
            SaleDate = saleDate,
            TotalAmount = totalAmount,
        };

    private static Ticket CreateTicket(Guid saleId, Guid rideId, string ticketCode) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = rideId,
            TicketCode = ticketCode,
            UsageDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            UsageTime = new TimeOnly(10, 0),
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
}
