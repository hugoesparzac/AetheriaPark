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

    [Fact]
    public async Task GetSales_PagesBeyondTheFirstPageAndAcceptsThirtyPerPage()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = CreateBuyer("Ada", "Lovelace", "DOC-PAGES-001");
        Ride ride = CreateRide("Carrusel");
        DateTimeOffset now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        List<Sale> sales = [];
        List<Ticket> tickets = [];
        for (int index = 0; index < 12; index++)
        {
            Sale sale = CreateSale(employeeId, buyer.Id, now.AddHours(-index), 10m);
            sales.Add(sale);
            tickets.Add(CreateTicket(sale.Id, ride.Id, $"AP-PAGES-{index:D2}"));
        }

        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            db.Sales.AddRange(sales);
            db.Tickets.AddRange(tickets);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage secondPageResponse = await client.GetAsync(
            new Uri("/api/sales?page=2&pageSize=10", UriKind.Relative));
        HttpResponseMessage thirtyPerPageResponse = await client.GetAsync(
            new Uri("/api/sales?page=1&pageSize=30", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, secondPageResponse.StatusCode);
        PagedResult<SaleListItemResponse>? secondPage =
            await secondPageResponse.Content.ReadFromJsonAsync<PagedResult<SaleListItemResponse>>();
        Assert.NotNull(secondPage);
        Assert.Equal(2, secondPage.Page);
        Assert.Equal(12, secondPage.TotalCount);
        Assert.Equal(2, secondPage.TotalPages);
        Assert.Collection(
            secondPage.Items,
            item => Assert.Equal(sales[10].Id, item.Id),
            item => Assert.Equal(sales[11].Id, item.Id));

        Assert.Equal(HttpStatusCode.OK, thirtyPerPageResponse.StatusCode);
        PagedResult<SaleListItemResponse>? thirtyPerPage =
            await thirtyPerPageResponse.Content.ReadFromJsonAsync<
                PagedResult<SaleListItemResponse>>();
        Assert.NotNull(thirtyPerPage);
        Assert.Equal(12, thirtyPerPage.Items.Count);
        Assert.Equal(1, thirtyPerPage.TotalPages);
    }

    [Theory]
    [InlineData("  AP-20261211-AAAA1111  ", "Ada Lovelace")]
    [InlineData("lovel", "Ada Lovelace")]
    [InlineData("ada lovelace", "Ada Lovelace")]
    [InlineData("CC-SEARCH", "Grace Hopper")]
    [InlineData("%", null)]
    [InlineData("_", null)]
    [InlineData("NO-MATCH", null)]
    public async Task GetSales_FiltersByTicketCodeBuyerNameOrDocument(
        string search,
        string? expectedBuyerName)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        (_, Guid otherEmployeeId) = await CreateRideOperatorUserAsync();
        Buyer firstBuyer = CreateBuyer("Ada", "Lovelace", "DOC-SEARCH-001");
        Buyer secondBuyer = CreateBuyer("Grace", "Hopper", "CC-SEARCH-002");
        Ride ride = CreateRide("Carrusel");
        Ride unassignedRide = CreateRide("Sin asignar");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Sale firstSale = CreateSale(employeeId, firstBuyer.Id, now.AddHours(-1), 20m);
        Sale secondSale = CreateSale(employeeId, secondBuyer.Id, now.AddHours(-2), 30m);
        Sale hiddenSale = CreateSale(otherEmployeeId, firstBuyer.Id, now.AddHours(-3), 40m);
        await using (AetheriaParkDbContext db = new(_options))
        {
            db.Buyers.AddRange(firstBuyer, secondBuyer);
            db.Rides.AddRange(ride, unassignedRide);
            db.Sales.AddRange(firstSale, secondSale, hiddenSale);
            db.Tickets.AddRange(
                CreateTicket(firstSale.Id, ride.Id, "AP-20261211-AAAA1111"),
                CreateTicket(secondSale.Id, ride.Id, "AP-20261211-BBBB2222"),
                CreateTicket(hiddenSale.Id, unassignedRide.Id, "AP-HIDDEN-SEARCH-1"));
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

    [Fact]
    public async Task GetSaleDetail_ReturnsFullSummaryWithOperatorAndTickets()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = CreateBuyer("Ada", "Lovelace", "DOC-DETAIL-API-001");
        buyer.Phone = "555-0100";
        Ride ride = CreateRide("Carrusel");
        DateTimeOffset saleDate = new(2026, 12, 11, 17, 0, 0, TimeSpan.Zero);
        Sale sale = CreateSale(employeeId, buyer.Id, saleDate, 50.50m);
        Ticket firstTicket = CreateTicket(sale.Id, ride.Id, "AP-20261211-AAAA1111");
        firstTicket.UsageDate = new DateOnly(2026, 12, 12);
        firstTicket.UsageTime = new TimeOnly(10, 0);
        firstTicket.UnitPrice = 25.25m;
        Ticket secondTicket = CreateTicket(sale.Id, ride.Id, "AP-20261211-BBBB2222");
        secondTicket.UsageDate = new DateOnly(2026, 12, 12);
        secondTicket.UsageTime = new TimeOnly(10, 30);
        secondTicket.UnitPrice = 25.25m;
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            _ = db.Rides.Add(ride);
            _ = db.Sales.Add(sale);
            db.Tickets.AddRange(firstTicket, secondTicket);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/sales/{sale.Id}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SaleDetailResponse? detail =
            await response.Content.ReadFromJsonAsync<SaleDetailResponse>();
        Assert.NotNull(detail);
        Assert.Equal(sale.Id, detail.Id);
        Assert.Equal("Grace Hopper", detail.EmployeeName);
        Assert.Equal(buyer.Id, detail.Buyer.Id);
        Assert.Equal("Ada", detail.Buyer.FirstName);
        Assert.Equal("Lovelace", detail.Buyer.LastName);
        Assert.Equal("DOC-DETAIL-API-001", detail.Buyer.DocumentNumber);
        Assert.Equal("555-0100", detail.Buyer.Phone);
        Assert.Equal(saleDate, detail.SaleDate);
        Assert.Equal(50.50m, detail.TotalAmount);
        Assert.Collection(
            detail.Tickets,
            ticket =>
            {
                Assert.Equal("AP-20261211-AAAA1111", ticket.TicketCode);
                Assert.Equal("Carrusel", ticket.RideName);
                Assert.Equal(new DateOnly(2026, 12, 12), ticket.UsageDate);
                Assert.Equal(new TimeOnly(10, 0), ticket.UsageTime);
                Assert.Equal(25.25m, ticket.UnitPrice);
            },
            ticket =>
            {
                Assert.Equal("AP-20261211-BBBB2222", ticket.TicketCode);
                Assert.Equal("Carrusel", ticket.RideName);
                Assert.Equal(new TimeOnly(10, 30), ticket.UsageTime);
                Assert.Equal(25.25m, ticket.UnitPrice);
            });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetSaleDetail_Returns404ForMissingOrCanceledSale(bool canceled)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer? buyer = canceled ? CreateBuyer("Ada", "Lovelace", "DOC-CANCELED-001") : null;
        Sale seededSale = CreateSale(
            employeeId,
            buyer?.Id ?? Guid.CreateVersion7(),
            new DateTimeOffset(2026, 12, 11, 17, 0, 0, TimeSpan.Zero),
            30m);
        seededSale.DeletedAt = canceled ? DateTimeOffset.UtcNow : null;
        var requestedSaleId = Guid.CreateVersion7();
        if (buyer is not null)
        {
            await using AetheriaParkDbContext db = new(_options);
            _ = db.Buyers.Add(buyer);
            _ = db.Sales.Add(seededSale);
            _ = await db.SaveChangesAsync();
            requestedSaleId = seededSale.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/sales/{requestedSaleId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Venta no encontrada", problem.Title);
        Assert.Equal("La venta no existe o fue cancelada.", problem.Detail);
    }

    [Fact]
    public async Task GetSaleDetail_Returns403ForUnrelatedSaleAndAllowsAssignedRideTicket()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        (_, Guid otherEmployeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = CreateBuyer("Ada", "Lovelace", "DOC-ACCESS-001");
        Ride assignedRide = CreateRide("Carrusel");
        Ride unassignedRide = CreateRide("Montaña Rusa");
        Sale unrelatedSale = CreateSale(
            otherEmployeeId,
            buyer.Id,
            new DateTimeOffset(2026, 12, 11, 17, 0, 0, TimeSpan.Zero),
            10m);
        Sale assignedRideSale = CreateSale(
            otherEmployeeId,
            buyer.Id,
            new DateTimeOffset(2026, 12, 11, 16, 0, 0, TimeSpan.Zero),
            10m);
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(buyer);
            db.Rides.AddRange(assignedRide, unassignedRide);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = assignedRide.Id,
            });
            db.Sales.AddRange(unrelatedSale, assignedRideSale);
            db.Tickets.AddRange(
                CreateTicket(unrelatedSale.Id, unassignedRide.Id, "AP-ACCESS-UNRELATED"),
                CreateTicket(assignedRideSale.Id, assignedRide.Id, "AP-ACCESS-ASSIGNED"));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage unrelatedResponse = await client.GetAsync(
            new Uri($"/api/sales/{unrelatedSale.Id}", UriKind.Relative));
        HttpResponseMessage assignedRideResponse = await client.GetAsync(
            new Uri($"/api/sales/{assignedRideSale.Id}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, unrelatedResponse.StatusCode);
        ProblemDetails? problem =
            await unrelatedResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Acceso denegado", problem.Title);
        Assert.Equal("No tienes acceso a esta venta.", problem.Detail);

        Assert.Equal(HttpStatusCode.OK, assignedRideResponse.StatusCode);
        SaleDetailResponse? detail =
            await assignedRideResponse.Content.ReadFromJsonAsync<SaleDetailResponse>();
        Assert.NotNull(detail);
        Assert.Equal(assignedRideSale.Id, detail.Id);
        SaleTicketResponse ticket = Assert.Single(detail.Tickets);
        Assert.Equal("AP-ACCESS-ASSIGNED", ticket.TicketCode);
    }

    [Fact]
    public async Task GetSalesHistory_RetainsSoftDeletedRelatedRecordsAndExcludesCanceledOnes()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        (_, Guid removedEmployeeId) = await CreateRideOperatorUserAsync();
        DateTimeOffset now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        Buyer removedBuyer = CreateBuyer("Ada", "Lovelace", "DOC-REMOVED-001");
        removedBuyer.DeletedAt = now;
        Ride removedRide = CreateRide("Atracción retirada");
        removedRide.DeletedAt = now;
        Ride activeAssignedRide = CreateRide("Carrusel");
        Ride unassignedRide = CreateRide("Sin asignar");
        Sale ownSale = CreateSale(employeeId, removedBuyer.Id, now.AddHours(-1), 20m);
        Sale assignedRideSale = CreateSale(
            removedEmployeeId,
            removedBuyer.Id,
            now.AddHours(-2),
            20m);
        Sale hiddenSale = CreateSale(removedEmployeeId, removedBuyer.Id, now.AddHours(-3), 20m);
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(removedBuyer);
            db.Rides.AddRange(removedRide, activeAssignedRide, unassignedRide);
            Employee removedEmployee = await db.Employees.SingleAsync(
                employee => employee.Id == removedEmployeeId);
            removedEmployee.DeletedAt = now;
            db.EmployeeRides.AddRange(
                new EmployeeRide
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = employeeId,
                    RideId = activeAssignedRide.Id,
                },
                new EmployeeRide
                {
                    Id = Guid.CreateVersion7(),
                    EmployeeId = employeeId,
                    RideId = unassignedRide.Id,
                    DeletedAt = now,
                });
            db.Sales.AddRange(ownSale, assignedRideSale, hiddenSale);
            Ticket activeTicket = CreateTicket(ownSale.Id, removedRide.Id, "AP-REMOVED-ACTIVE");
            Ticket canceledTicket = CreateTicket(ownSale.Id, removedRide.Id, "AP-REMOVED-CANCELED");
            canceledTicket.DeletedAt = now;
            db.Tickets.AddRange(
                activeTicket,
                canceledTicket,
                CreateTicket(assignedRideSale.Id, activeAssignedRide.Id, "AP-REMOVED-ASSIGNED"),
                CreateTicket(hiddenSale.Id, unassignedRide.Id, "AP-REMOVED-HIDDEN"));
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/sales?page=1&pageSize=10", UriKind.Relative));
        HttpResponseMessage ownDetailResponse = await client.GetAsync(
            new Uri($"/api/sales/{ownSale.Id}", UriKind.Relative));
        HttpResponseMessage assignedDetailResponse = await client.GetAsync(
            new Uri($"/api/sales/{assignedRideSale.Id}", UriKind.Relative));
        HttpResponseMessage hiddenDetailResponse = await client.GetAsync(
            new Uri($"/api/sales/{hiddenSale.Id}", UriKind.Relative));

        // Assert: history keeps deleted buyers/rides and drops canceled tickets
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<SaleListItemResponse>? page =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<SaleListItemResponse>>();
        Assert.NotNull(page);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        Assert.All(page.Items, item => Assert.Equal("Ada Lovelace", item.BuyerFullName));
        Assert.Equal(1, page.Items.Single(item => item.Id == ownSale.Id).TicketCount);

        Assert.Equal(HttpStatusCode.OK, ownDetailResponse.StatusCode);
        SaleDetailResponse? ownDetail =
            await ownDetailResponse.Content.ReadFromJsonAsync<SaleDetailResponse>();
        Assert.NotNull(ownDetail);
        Assert.Equal("Ada", ownDetail.Buyer.FirstName);
        SaleTicketResponse ownTicket = Assert.Single(ownDetail.Tickets);
        Assert.Equal("AP-REMOVED-ACTIVE", ownTicket.TicketCode);
        Assert.Equal("Atracción retirada", ownTicket.RideName);

        Assert.Equal(HttpStatusCode.OK, assignedDetailResponse.StatusCode);
        SaleDetailResponse? assignedDetail =
            await assignedDetailResponse.Content.ReadFromJsonAsync<SaleDetailResponse>();
        Assert.NotNull(assignedDetail);
        Assert.Equal("Grace Hopper", assignedDetail.EmployeeName);

        Assert.Equal(HttpStatusCode.Forbidden, hiddenDetailResponse.StatusCode);
    }

    [Fact]
    public async Task GetSales_TrimsSearchBeforeValidatingLength()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        string paddedSearch = $"  {new string('a', 255)}  ";
        string blankSearch = new(' ', 256);

        // Act
        HttpResponseMessage paddedResponse = await client.GetAsync(
            new Uri(
                $"/api/sales?page=1&pageSize=10&search={Uri.EscapeDataString(paddedSearch)}",
                UriKind.Relative));
        HttpResponseMessage blankResponse = await client.GetAsync(
            new Uri(
                $"/api/sales?page=1&pageSize=10&search={Uri.EscapeDataString(blankSearch)}",
                UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, paddedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, blankResponse.StatusCode);
    }

    [Theory]
    [InlineData("LIST", null, HttpStatusCode.Unauthorized)]
    [InlineData("LIST", "Admin", HttpStatusCode.Forbidden)]
    [InlineData("DETAIL", null, HttpStatusCode.Unauthorized)]
    [InlineData("DETAIL", "Admin", HttpStatusCode.Forbidden)]
    public async Task SalesHistoryEndpoints_DenyAdminAndUnauthenticated(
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

        string requestPath = action == "LIST"
            ? "/api/sales?page=1&pageSize=10"
            : $"/api/sales/{Guid.CreateVersion7()}";

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri(requestPath, UriKind.Relative));

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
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
