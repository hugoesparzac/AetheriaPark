using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AetheriaPark.Business.Features.Reports;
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

namespace AetheriaPark.IntegrationTests.Features.Reports;

[Collection(PostgreSqlCollection.Name)]
public sealed class ReportEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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

    [Theory]
    [InlineData("/api/reports/context")]
    [InlineData("/api/reports/daily-tickets?date=2026-12-07")]
    [InlineData("/api/reports/daily-revenue?date=2026-12-07")]
    [InlineData("/api/reports/monthly-revenue?month=12&year=2026")]
    [InlineData("/api/reports/operator-assignments")]
    [InlineData("/api/reports/top-monthly-buyer?month=12&year=2026")]
    [InlineData("/api/reports/top-selling-ride")]
    public async Task ReportEndpoints_DenyUnauthenticatedAndRideOperatorAccess(string path)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient anonymousClient = factory.CreateClient();
        using HttpClient operatorClient = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        operatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        using HttpResponseMessage anonymousResponse = await anonymousClient.GetAsync(
            new Uri(path, UriKind.Relative));
        using HttpResponseMessage operatorResponse = await operatorClient.GetAsync(
            new Uri(path, UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, operatorResponse.StatusCode);
    }

    [Fact]
    public async Task GetDailyTickets_ByRideScopesCountAndReconcilesWithAllRidesTotal()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-HTTP-001",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-HTTP-001",
            Email = "grace.scope@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride activeRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride deactivatedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = false,
        };
        Ride removedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 25.25m,
            IsActive = true,
            DeletedAt = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero),
        };
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 101m,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            seed.Rides.AddRange(activeRide, deactivatedRide, removedRide);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(
                CreateTicket(saleId, activeRide.Id, "AP-REPORT-HTTP-0001"),
                CreateTicket(saleId, activeRide.Id, "AP-REPORT-HTTP-0002"),
                CreateTicket(saleId, deactivatedRide.Id, "AP-REPORT-HTTP-0003"),
                CreateTicket(saleId, removedRide.Id, "AP-REPORT-HTTP-0004"));
            _ = await seed.SaveChangesAsync();
        }

        // Act
        DailyTicketsReportResponse allRides = await GetDailyTicketsAsync(
            client,
            "date=2026-12-07");
        DailyTicketsReportResponse activeRideReport = await GetDailyTicketsAsync(
            client,
            $"date=2026-12-07&rideId={activeRide.Id}");
        DailyTicketsReportResponse deactivatedRideReport = await GetDailyTicketsAsync(
            client,
            $"date=2026-12-07&rideId={deactivatedRide.Id}");
        DailyTicketsReportResponse removedRideReport = await GetDailyTicketsAsync(
            client,
            $"date=2026-12-07&rideId={removedRide.Id}");

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 7), allRides.Date);
        Assert.Null(allRides.RideId);
        Assert.Null(allRides.RideName);
        Assert.Equal(4, allRides.Count);
        Assert.Equal(activeRide.Id, activeRideReport.RideId);
        Assert.Equal("Carrusel", activeRideReport.RideName);
        Assert.Equal(2, activeRideReport.Count);
        Assert.Equal(deactivatedRide.Id, deactivatedRideReport.RideId);
        Assert.Equal("Rueda", deactivatedRideReport.RideName);
        Assert.Equal(1, deactivatedRideReport.Count);
        Assert.Equal(removedRide.Id, removedRideReport.RideId);
        Assert.Equal("Splash", removedRideReport.RideName);
        Assert.Equal(1, removedRideReport.Count);
        Assert.Equal(
            allRides.Count,
            activeRideReport.Count + deactivatedRideReport.Count + removedRideReport.Count);
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest, "date", "La fecha es obligatoria.")]
    [InlineData(
        "?date=2026-13-45",
        HttpStatusCode.BadRequest,
        "date",
        "La fecha no es válida. Usa el formato AAAA-MM-DD.")]
    [InlineData(
        "?date=2027-02-29",
        HttpStatusCode.BadRequest,
        "date",
        "La fecha no es válida. Usa el formato AAAA-MM-DD.")]
    [InlineData(
        "?date=9999-12-31",
        HttpStatusCode.BadRequest,
        "date",
        "La fecha no es válida. Usa el formato AAAA-MM-DD.")]
    [InlineData(
        "?date=2026-12-07&rideId=abc",
        HttpStatusCode.BadRequest,
        "rideId",
        "La atracción no es válida.")]
    [InlineData(
        "?date=2026-12-07&rideId=01900000-0000-7000-8000-000000000001",
        HttpStatusCode.NotFound,
        null,
        "La atracción no existe.")]
    public async Task GetDailyTickets_RejectsMissingInvalidDateAndUnknownRideWithSpanishProblems(
        string query,
        HttpStatusCode expectedStatus,
        string? expectedField,
        string expectedMessage)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));

        // Act
        using HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/reports/daily-tickets{query}", UriKind.Relative));

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        if (expectedStatus == HttpStatusCode.NotFound)
        {
            ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal("Atracción no encontrada", problem.Title);
            Assert.Equal(expectedMessage, problem.Detail);
            return;
        }

        ValidationProblemDetails? validationProblem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(validationProblem);
        Assert.Equal("Datos inválidos", validationProblem.Title);
        Assert.NotNull(expectedField);
        Assert.Contains(expectedMessage, validationProblem.Errors[expectedField]);
    }

    [Fact]
    public async Task GetDailyRevenue_ReturnsNetAndSaleCountWithZeroForEmptyDates()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-REVENUE-001",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-REVENUE-001",
            Email = "grace.daily.revenue@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        (Sale AtParkMidnight, Sale BeforeNextMidnight, Sale AtNextMidnight) sales = (
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
                30.50m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 8, 5, 0, 0, TimeSpan.Zero),
                10.25m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
                99.00m));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            seed.Sales.AddRange(sales.AtParkMidnight, sales.BeforeNextMidnight, sales.AtNextMidnight);
            _ = await seed.SaveChangesAsync();
        }

        // Act
        DailyRevenueReportResponse report = await GetDailyRevenueAsync(
            client,
            "date=2026-12-07");
        DailyRevenueReportResponse emptyDay = await GetDailyRevenueAsync(
            client,
            "date=2026-12-09");

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 7), report.Date);
        Assert.Equal(40.75m, report.NetAmount);
        Assert.Equal(2, report.SaleCount);
        Assert.Equal(new DateOnly(2026, 12, 9), emptyDay.Date);
        Assert.Equal(0m, emptyDay.NetAmount);
        Assert.Equal(0, emptyDay.SaleCount);
    }

    [Fact]
    public async Task GetMonthlyRevenue_ReturnsNetAndSaleCountForParkLocalMonth()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-REVENUE-002",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-REVENUE-002",
            Email = "grace.monthly.revenue@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        (Sale PreviousMonth, Sale AtMonthStart, Sale BeforeMonthEnd, Sale AtNextMonth) sales = (
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero),
                11.00m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
                25.50m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2026, 12, 31, 5, 59, 59, TimeSpan.Zero),
                30.25m),
            CreateSale(
                buyer.Id,
                operatorEmployee.Id,
                new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero),
                77.00m));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            seed.Sales.AddRange(
                sales.PreviousMonth,
                sales.AtMonthStart,
                sales.BeforeMonthEnd,
                sales.AtNextMonth);
            _ = await seed.SaveChangesAsync();
        }

        // Act
        MonthlyRevenueReportResponse report = await GetMonthlyRevenueAsync(
            client,
            "month=12&year=2026");
        MonthlyRevenueReportResponse emptyMonth = await GetMonthlyRevenueAsync(
            client,
            "month=10&year=2026");

        // Assert
        Assert.Equal(12, report.Month);
        Assert.Equal(2026, report.Year);
        Assert.Equal(55.75m, report.NetAmount);
        Assert.Equal(2, report.SaleCount);
        Assert.Equal(10, emptyMonth.Month);
        Assert.Equal(2026, emptyMonth.Year);
        Assert.Equal(0m, emptyMonth.NetAmount);
        Assert.Equal(0, emptyMonth.SaleCount);
    }

    [Theory]
    [InlineData("/api/reports/daily-revenue", "date", "La fecha es obligatoria.")]
    [InlineData(
        "/api/reports/daily-revenue?date=2026-02-30",
        "date",
        "La fecha no es válida. Usa el formato AAAA-MM-DD.")]
    [InlineData(
        "/api/reports/daily-revenue?date=9999-12-31",
        "date",
        "La fecha no es válida. Usa el formato AAAA-MM-DD.")]
    [InlineData("/api/reports/monthly-revenue", "month", "El mes es obligatorio.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=0&year=2026",
        "month",
        "El mes no es válido. Debe estar entre 1 y 12.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=13&year=2026",
        "month",
        "El mes no es válido. Debe estar entre 1 y 12.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=abc&year=2026",
        "month",
        "El mes no es válido. Debe estar entre 1 y 12.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=12",
        "year",
        "El año es obligatorio.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=12&year=1999",
        "year",
        "El año no es válido. Debe estar entre 2000 y 2100.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=12&year=2101",
        "year",
        "El año no es válido. Debe estar entre 2000 y 2100.")]
    [InlineData(
        "/api/reports/monthly-revenue?month=12&year=%202026",
        "year",
        "El año no es válido. Debe estar entre 2000 y 2100.")]
    [InlineData(
        "/api/reports/top-monthly-buyer?year=2026",
        "month",
        "El mes es obligatorio.")]
    [InlineData(
        "/api/reports/top-monthly-buyer?month=0&year=2026",
        "month",
        "El mes no es válido. Debe estar entre 1 y 12.")]
    [InlineData(
        "/api/reports/top-monthly-buyer?month=13&year=2026",
        "month",
        "El mes no es válido. Debe estar entre 1 y 12.")]
    [InlineData(
        "/api/reports/top-monthly-buyer?month=12",
        "year",
        "El año es obligatorio.")]
    [InlineData(
        "/api/reports/top-monthly-buyer?month=12&year=1999",
        "year",
        "El año no es válido. Debe estar entre 2000 y 2100.")]
    [InlineData(
        "/api/reports/top-monthly-buyer?month=12&year=2101",
        "year",
        "El año no es válido. Debe estar entre 2000 y 2100.")]
    public async Task GetReports_RejectInvalidDateMonthAndYearWithSpanishProblems(
        string path,
        string expectedField,
        string expectedMessage)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));

        // Act
        using HttpResponseMessage response = await client.GetAsync(
            new Uri(path, UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? validationProblem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(validationProblem);
        Assert.Equal("Datos inválidos", validationProblem.Title);
        Assert.Equal("Revisa los campos del formulario.", validationProblem.Detail);
        Assert.Contains(expectedMessage, validationProblem.Errors[expectedField]);
    }

    [Theory]
    [InlineData(1, 2000)]
    [InlineData(12, 2100)]
    public async Task GetTopMonthlyBuyer_AcceptsBoundaryMonthAndYear(int month, int year)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));

        // Act
        TopMonthlyBuyerReportResponse report = await GetTopMonthlyBuyerAsync(
            client,
            $"month={month}&year={year}");

        // Assert
        Assert.Equal(month, report.Month);
        Assert.Equal(year, report.Year);
        Assert.Null(report.Buyer);
    }

    [Fact]
    public async Task GetDailyRevenue_ReflectsTicketCancellationThroughSalesApi()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient adminClient = factory.CreateClient();
        (Guid adminUserId, Guid adminEmployeeId) = await CreateAdminUserAsync();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", adminUserId, adminEmployeeId));
        (Guid operatorUserId, Guid operatorEmployeeId) = await CreateRideOperatorUserAsync();
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-REVENUE-003",
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel Cancelaciones",
            TicketPrice = 25.25m,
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
            EmployeeId = operatorEmployeeId,
            RideId = ride.Id,
        };
        DateTimeOffset saleDate = DateTimeOffset.UtcNow;
        DateOnly parkDate = GetParkDate(saleDate);
        DateOnly usageDate = parkDate.AddDays(2);
        var sale = new Sale
        {
            Id = Guid.CreateVersion7(),
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployeeId,
            SaleDate = saleDate,
            TotalAmount = 50.50m,
        };
        Ticket canceledTicket = CreateTicket(
            sale.Id,
            ride.Id,
            "AP-REPORT-0000000018",
            usageDate,
            new TimeOnly(10, 0));
        Ticket remainingTicket = CreateTicket(
            sale.Id,
            ride.Id,
            "AP-REPORT-0000000019",
            usageDate,
            new TimeOnly(10, 30));
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Rides.Add(ride);
            _ = seed.RideSchedules.Add(schedule);
            _ = seed.EmployeeRides.Add(assignment);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(canceledTicket, remainingTicket);
            _ = await seed.SaveChangesAsync();
        }

        using HttpClient operatorClient = factory.CreateClient();
        operatorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", operatorUserId, operatorEmployeeId));

        // Act
        using HttpResponseMessage cancelResponse = await operatorClient.DeleteAsync(
            new Uri($"/api/sales/{sale.Id}/tickets/{canceledTicket.Id}", UriKind.Relative));
        DailyRevenueReportResponse report = await GetDailyRevenueAsync(
            adminClient,
            $"date={parkDate:yyyy-MM-dd}");

        // Assert
        string cancelBody = await cancelResponse.Content.ReadAsStringAsync();
        Assert.True(
            cancelResponse.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {cancelResponse.StatusCode}: {cancelBody}");
        SaleTicketCancellationResponse? cancellation =
            await cancelResponse.Content.ReadFromJsonAsync<SaleTicketCancellationResponse>();
        Assert.NotNull(cancellation);
        Assert.Equal(25.25m, cancellation.TotalAmount);
        Assert.False(cancellation.SaleCanceled);
        Assert.Equal(25.25m, report.NetAmount);
        Assert.Equal(1, report.SaleCount);
    }

    [Fact]
    public async Task GetMonthlyRevenue_ReportsBothMonthAndYearErrors()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));

        // Act
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/reports/monthly-revenue?month=13&year=1999", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? validationProblem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(validationProblem);
        Assert.Contains(
            "El mes no es válido. Debe estar entre 1 y 12.",
            validationProblem.Errors["month"]);
        Assert.Contains(
            "El año no es válido. Debe estar entre 2000 y 2100.",
            validationProblem.Errors["year"]);
    }

    [Fact]
    public async Task GetReportContext_ListsActiveDeactivatedAndRemovedRidesWithStatus()
    {
        // Arrange
        DateTimeOffset utcNow = new(2026, 12, 14, 3, 30, 0, TimeSpan.Zero);
        await using AetheriaParkWebApplicationFactory factory = CreateFactory(utcNow);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Ride activeRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride deactivatedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = false,
        };
        Ride removedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 25.25m,
            IsActive = true,
            DeletedAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        };
        Ride removedInactiveRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tobogán",
            TicketPrice = 25.25m,
            IsActive = false,
            DeletedAt = new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero),
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            seed.Rides.AddRange(activeRide, deactivatedRide, removedRide, removedInactiveRide);
            _ = await seed.SaveChangesAsync();
        }

        // Act
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/reports/context", UriKind.Relative));

        // Assert
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        ReportContextResponse? context =
            await response.Content.ReadFromJsonAsync<ReportContextResponse>();
        Assert.NotNull(context);
        Assert.Equal(new DateOnly(2026, 12, 13), context.ParkDate);
        Assert.Equal("America/Mexico_City", context.ParkTimeZone);
        Assert.Equal(
            [activeRide.Id, deactivatedRide.Id, removedRide.Id, removedInactiveRide.Id],
            context.Rides.Select(ride => ride.Id));
        Assert.Equal(
            ["Carrusel", "Rueda", "Splash", "Tobogán"],
            context.Rides.Select(ride => ride.Name));
        Assert.Equal(
            ["Active", "Inactive", "Removed", "Removed"],
            context.Rides.Select(ride => ride.Status));
    }

    [Fact]
    public async Task GetOperatorAssignments_ExcludesAdminsRemovedEmployeesAndRemovedRidesAndAssignments()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-STAFF-001",
            Email = "grace.staff@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Employee removedOperator = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Alan",
            LastName = "Turing",
            DocumentNumber = "EMP-STAFF-002",
            Email = "alan.staff@aetheria.park",
            Role = EmployeeRole.RideOperator,
            DeletedAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        };
        Employee adminEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "EMP-STAFF-003",
            Email = "ada.staff@aetheria.park",
            Role = EmployeeRole.Admin,
        };
        Employee assignmentRemovedOperator = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Katherine",
            LastName = "Johnson",
            DocumentNumber = "EMP-STAFF-004",
            Email = "katherine.staff@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride activeRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride deactivatedRide = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = false,
        };
        Ride removedRideAssigned = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 25.25m,
            IsActive = true,
            DeletedAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        };
        Ride rideWithRemovedAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Tobogán",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            seed.Employees.AddRange(
                operatorEmployee,
                removedOperator,
                adminEmployee,
                assignmentRemovedOperator);
            seed.Rides.AddRange(
                activeRide,
                deactivatedRide,
                removedRideAssigned,
                rideWithRemovedAssignment);
            seed.EmployeeRides.AddRange(
                CreateAssignment(operatorEmployee.Id, activeRide.Id),
                CreateAssignment(operatorEmployee.Id, deactivatedRide.Id),
                CreateAssignment(operatorEmployee.Id, removedRideAssigned.Id),
                CreateAssignment(
                    operatorEmployee.Id,
                    rideWithRemovedAssignment.Id,
                    deletedAt: new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero)),
                CreateAssignment(removedOperator.Id, rideWithRemovedAssignment.Id),
                CreateAssignment(
                    assignmentRemovedOperator.Id,
                    rideWithRemovedAssignment.Id,
                    deletedAt: new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero)));
            _ = await seed.SaveChangesAsync();
        }

        // Act
        OperatorAssignmentsReportResponse report = await GetOperatorAssignmentsAsync(client);

        // Assert
        Assert.Equal(2, report.TotalOperators);
        Assert.Equal(1, report.UnassignedOperators);
        Assert.Collection(
            report.Operators,
            operatorReport =>
            {
                Assert.Equal(operatorEmployee.Id, operatorReport.EmployeeId);
                Assert.Equal("Grace Hopper", operatorReport.FullName);
                Assert.Equal("EMP-STAFF-001", operatorReport.DocumentNumber);
                Assert.Equal("grace.staff@aetheria.park", operatorReport.Email);
                Assert.Equal(2, operatorReport.AssignedRideCount);
                Assert.Equal(
                    ["Carrusel", "Rueda"],
                    operatorReport.Rides.Select(ride => ride.Name));
                Assert.Equal(
                    ["Active", "Inactive"],
                    operatorReport.Rides.Select(ride => ride.Status));
            },
            operatorReport =>
            {
                Assert.Equal(assignmentRemovedOperator.Id, operatorReport.EmployeeId);
                Assert.Equal("Katherine Johnson", operatorReport.FullName);
                Assert.Equal(0, operatorReport.AssignedRideCount);
                Assert.Empty(operatorReport.Rides);
            });
    }

    [Fact]
    public async Task GetOperatorAssignments_KeepsUnassignedOperatorsVisibleAndOrdersAlphabetically()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Guid firstGraceId = new("00000000-0000-0000-0000-000000000101");
        Guid secondGraceId = new("00000000-0000-0000-0000-000000000102");
        Employee alanOperator = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Alan",
            LastName = "Turing",
            DocumentNumber = "EMP-STAFF-203",
            Email = "alan.order@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Employee secondGraceOperator = new()
        {
            Id = secondGraceId,
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-STAFF-202",
            Email = "grace.two@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Employee adaOperator = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Hopper",
            DocumentNumber = "EMP-STAFF-201",
            Email = "ada.order@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Employee firstGraceOperator = new()
        {
            Id = firstGraceId,
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-STAFF-200",
            Email = "grace.one@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride carrusel = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride rueda = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride splash = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            // Deliberately unsorted: the report must not rely on insertion order.
            seed.Employees.AddRange(
                alanOperator,
                secondGraceOperator,
                adaOperator,
                firstGraceOperator);
            seed.Rides.AddRange(carrusel, rueda, splash);
            seed.EmployeeRides.AddRange(
                CreateAssignment(firstGraceOperator.Id, rueda.Id),
                CreateAssignment(firstGraceOperator.Id, carrusel.Id),
                CreateAssignment(adaOperator.Id, splash.Id));
            _ = await seed.SaveChangesAsync();
        }

        // Act
        OperatorAssignmentsReportResponse report = await GetOperatorAssignmentsAsync(client);

        // Assert
        Assert.Equal(4, report.TotalOperators);
        Assert.Equal(2, report.UnassignedOperators);
        Assert.Equal(
            ["Ada Hopper", "Grace Hopper", "Grace Hopper", "Alan Turing"],
            report.Operators.Select(operatorReport => operatorReport.FullName));
        Assert.Equal(
            [adaOperator.Id, firstGraceId, secondGraceId, alanOperator.Id],
            report.Operators.Select(operatorReport => operatorReport.EmployeeId));
        OperatorAssignmentResponse adaReport = report.Operators[0];
        Assert.Equal(1, adaReport.AssignedRideCount);
        Assert.Equal(["Splash"], adaReport.Rides.Select(ride => ride.Name));
        OperatorAssignmentResponse firstGraceReport = report.Operators[1];
        Assert.Equal(2, firstGraceReport.AssignedRideCount);
        Assert.Equal(
            ["Carrusel", "Rueda"],
            firstGraceReport.Rides.Select(ride => ride.Name));
        OperatorAssignmentResponse secondGraceReport = report.Operators[2];
        Assert.Equal(0, secondGraceReport.AssignedRideCount);
        Assert.Empty(secondGraceReport.Rides);
        OperatorAssignmentResponse unassignedOperator = report.Operators[3];
        Assert.Equal("Alan Turing", unassignedOperator.FullName);
        Assert.Equal(0, unassignedOperator.AssignedRideCount);
        Assert.Empty(unassignedOperator.Rides);
    }

    [Fact]
    public async Task GetOperatorAssignments_SerializesCamelCaseContract()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-CONTRACT-001",
            Email = "grace.contract@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            seed.EmployeeRides.Add(CreateAssignment(operatorEmployee.Id, ride.Id));
            _ = await seed.SaveChangesAsync();
        }

        // Act
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/reports/operator-assignments", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(responseBody);
        JsonElement root = document.RootElement;
        Assert.Equal(
            ["totalOperators", "unassignedOperators", "operators"],
            root.EnumerateObject().Select(property => property.Name));
        JsonElement operatorElement = Assert.Single(
            root.GetProperty("operators").EnumerateArray());
        Assert.Equal(
            ["employeeId", "fullName", "documentNumber", "email", "assignedRideCount", "rides"],
            operatorElement.EnumerateObject().Select(property => property.Name));
        JsonElement rideElement = Assert.Single(
            operatorElement.GetProperty("rides").EnumerateArray());
        Assert.Equal(
            ["rideId", "name", "status"],
            rideElement.EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task GetOperatorAssignments_WhenNoActiveOperators_ReturnsZeroTotalsAndEmptyList()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Employee removedOperator = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Alan",
            LastName = "Turing",
            DocumentNumber = "EMP-STAFF-201",
            Email = "alan.empty@aetheria.park",
            Role = EmployeeRole.RideOperator,
            DeletedAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Employees.Add(removedOperator);
            _ = await seed.SaveChangesAsync();
        }

        // Act
        OperatorAssignmentsReportResponse report = await GetOperatorAssignmentsAsync(client);

        // Assert
        Assert.Equal(0, report.TotalOperators);
        Assert.Equal(0, report.UnassignedOperators);
        Assert.Empty(report.Operators);
    }

    [Fact]
    public async Task GetOperatorAssignments_ReflectsRoleChanges()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Employee promotedEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-STAFF-301",
            Email = "grace.roles@aetheria.park",
            Role = EmployeeRole.Admin,
        };
        Employee demotedEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Alan",
            LastName = "Turing",
            DocumentNumber = "EMP-STAFF-302",
            Email = "alan.roles@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        await using (AetheriaParkDbContext seed = new(_options))
        {
            seed.Employees.AddRange(promotedEmployee, demotedEmployee);
            _ = seed.Rides.Add(ride);
            seed.EmployeeRides.Add(CreateAssignment(demotedEmployee.Id, ride.Id));
            _ = await seed.SaveChangesAsync();
        }

        // Act
        OperatorAssignmentsReportResponse reportBeforeChanges =
            await GetOperatorAssignmentsAsync(client);

        // Assert
        Assert.Equal(1, reportBeforeChanges.TotalOperators);
        Assert.Equal(0, reportBeforeChanges.UnassignedOperators);
        OperatorAssignmentResponse operatorBeforeChanges =
            Assert.Single(reportBeforeChanges.Operators);
        Assert.Equal("Alan Turing", operatorBeforeChanges.FullName);

        // Act
        await UpdateRoleAsync(promotedEmployee.Id, EmployeeRole.RideOperator);
        await UpdateRoleAsync(demotedEmployee.Id, EmployeeRole.Admin);
        OperatorAssignmentsReportResponse reportAfterChanges =
            await GetOperatorAssignmentsAsync(client);

        // Assert
        Assert.Equal(1, reportAfterChanges.TotalOperators);
        Assert.Equal(1, reportAfterChanges.UnassignedOperators);
        OperatorAssignmentResponse operatorAfterChanges =
            Assert.Single(reportAfterChanges.Operators);
        Assert.Equal("Grace Hopper", operatorAfterChanges.FullName);
        Assert.Equal(0, operatorAfterChanges.AssignedRideCount);
        Assert.Empty(operatorAfterChanges.Rides);
    }

    private AetheriaParkWebApplicationFactory CreateFactory(DateTimeOffset utcNow) =>
        new(
            fixture,
            services =>
            {
                _ = services.RemoveAll<TimeProvider>();
                _ = services.AddSingleton<TimeProvider>(new FixedTimeProvider(utcNow));
            });

    [Fact]
    public async Task GetTopMonthlyBuyer_ReturnsTopBuyerForMonthAndEmptyStateWithoutSales()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-HTTP-101",
            DeletedAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-HTTP-101",
            Email = "grace.top.buyer@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var saleId = Guid.CreateVersion7();
        Sale sale = new()
        {
            Id = saleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 19, 0, 0, TimeSpan.Zero),
            TotalAmount = 50.50m,
        };
        Ticket ticket1 = CreateTicket(saleId, ride.Id, "AP-REPORT-HTTP-0001");
        Ticket ticket2 = CreateTicket(saleId, ride.Id, "AP-REPORT-HTTP-0002");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(ride);
            _ = seed.Sales.Add(sale);
            seed.Tickets.AddRange(ticket1, ticket2);
            _ = await seed.SaveChangesAsync();
        }

        // Act
        TopMonthlyBuyerReportResponse report = await GetTopMonthlyBuyerAsync(
            client,
            "month=12&year=2026");
        TopMonthlyBuyerReportResponse emptyMonth = await GetTopMonthlyBuyerAsync(
            client,
            "month=11&year=2026");

        // Assert
        Assert.Equal(12, report.Month);
        Assert.Equal(2026, report.Year);
        Assert.NotNull(report.Buyer);
        Assert.Equal(buyer.Id, report.Buyer.BuyerId);
        Assert.Equal("Ada Lovelace", report.Buyer.FullName);
        Assert.Equal("BUY-REPORT-HTTP-101", report.Buyer.DocumentNumber);
        Assert.Equal(2, report.Buyer.TicketCount);
        Assert.Equal(50.50m, report.Buyer.NetAmount);
        Assert.Equal("Removed", report.Buyer.Status);
        Assert.Equal(11, emptyMonth.Month);
        Assert.Equal(2026, emptyMonth.Year);
        Assert.Null(emptyMonth.Buyer);
    }

    [Fact]
    public async Task GetTopSellingRide_ReturnsTopRideUpToNowAndEmptyState()
    {
        // Arrange
        DateTimeOffset utcNow = new(2026, 12, 16, 3, 30, 0, TimeSpan.Zero);
        await using AetheriaParkWebApplicationFactory factory = CreateFactory(utcNow);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateAdminUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        Buyer buyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-REPORT-HTTP-102",
        };
        Employee operatorEmployee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-REPORT-HTTP-102",
            Email = "grace.top.ride@aetheria.park",
            Role = EmployeeRole.RideOperator,
        };
        Ride splash = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Splash",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        Ride rueda = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Rueda",
            TicketPrice = 25.25m,
            IsActive = true,
        };
        var splashSaleId = Guid.CreateVersion7();
        Sale splashSale = new()
        {
            Id = splashSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 75.75m,
        };
        Ticket splashTicket1 = CreateTicket(splashSaleId, splash.Id, "AP-REPORT-HTTP-0003");
        Ticket splashTicket2 = CreateTicket(splashSaleId, splash.Id, "AP-REPORT-HTTP-0004");
        Ticket splashTicket3 = CreateTicket(splashSaleId, splash.Id, "AP-REPORT-HTTP-0005");
        var ruedaSaleId = Guid.CreateVersion7();
        Sale ruedaSale = new()
        {
            Id = ruedaSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero),
            TotalAmount = 25.25m,
        };
        Ticket ruedaTicket = CreateTicket(ruedaSaleId, rueda.Id, "AP-REPORT-HTTP-0006");
        var ruedaFutureSaleId = Guid.CreateVersion7();
        Sale ruedaFutureSale = new()
        {
            Id = ruedaFutureSaleId,
            BuyerId = buyer.Id,
            EmployeeId = operatorEmployee.Id,
            SaleDate = new DateTimeOffset(2026, 12, 16, 3, 30, 1, TimeSpan.Zero),
            TotalAmount = 101.00m,
        };
        Ticket ruedaFutureTicket1 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-HTTP-0007");
        Ticket ruedaFutureTicket2 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-HTTP-0008");
        Ticket ruedaFutureTicket3 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-HTTP-0009");
        Ticket ruedaFutureTicket4 = CreateTicket(
            ruedaFutureSaleId,
            rueda.Id,
            "AP-REPORT-HTTP-0010");
        await using (AetheriaParkDbContext seed = new(_options))
        {
            _ = seed.Buyers.Add(buyer);
            _ = seed.Employees.Add(operatorEmployee);
            _ = seed.Rides.Add(splash);
            _ = seed.Rides.Add(rueda);
            seed.Sales.AddRange(splashSale, ruedaSale, ruedaFutureSale);
            seed.Tickets.AddRange(
                splashTicket1,
                splashTicket2,
                splashTicket3,
                ruedaTicket,
                ruedaFutureTicket1,
                ruedaFutureTicket2,
                ruedaFutureTicket3,
                ruedaFutureTicket4);
            _ = await seed.SaveChangesAsync();
        }

        await using (AetheriaParkDbContext mutate = new(_options))
        {
            Ride storedRide = await mutate.Rides.SingleAsync(stored => stored.Id == splash.Id);
            storedRide.IsActive = false;
            storedRide.DeletedAt = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
            _ = await mutate.SaveChangesAsync();
        }

        // Act
        TopSellingRideReportResponse report = await GetTopSellingRideAsync(client);
        await using AetheriaParkWebApplicationFactory pastFactory = CreateFactory(
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using HttpClient pastClient = pastFactory.CreateClient();
        pastClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("Admin", userId, employeeId));
        TopSellingRideReportResponse empty = await GetTopSellingRideAsync(pastClient);

        // Assert
        Assert.NotNull(report.Ride);
        Assert.Equal(splash.Id, report.Ride.RideId);
        Assert.Equal("Splash", report.Ride.Name);
        Assert.Equal(3, report.Ride.TicketCount);
        Assert.Equal(75.75m, report.Ride.NetRevenue);
        Assert.Equal("Removed", report.Ride.Status);
        Assert.Null(empty.Ride);
    }

    private static async Task<TopSellingRideReportResponse> GetTopSellingRideAsync(
        HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/reports/top-selling-ride", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        TopSellingRideReportResponse? report =
            await response.Content.ReadFromJsonAsync<TopSellingRideReportResponse>();
        Assert.NotNull(report);
        return report;
    }

    private static async Task<TopMonthlyBuyerReportResponse> GetTopMonthlyBuyerAsync(
        HttpClient client,
        string query)
    {
        using HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/reports/top-monthly-buyer?{query}", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        TopMonthlyBuyerReportResponse? report =
            await response.Content.ReadFromJsonAsync<TopMonthlyBuyerReportResponse>();
        Assert.NotNull(report);
        return report;
    }

    private static async Task<DailyTicketsReportResponse> GetDailyTicketsAsync(
        HttpClient client,
        string query)
    {
        using HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/reports/daily-tickets?{query}", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        DailyTicketsReportResponse? report =
            await response.Content.ReadFromJsonAsync<DailyTicketsReportResponse>();
        Assert.NotNull(report);
        return report;
    }

    private static async Task<DailyRevenueReportResponse> GetDailyRevenueAsync(
        HttpClient client,
        string query)
    {
        using HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/reports/daily-revenue?{query}", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        DailyRevenueReportResponse? report =
            await response.Content.ReadFromJsonAsync<DailyRevenueReportResponse>();
        Assert.NotNull(report);
        return report;
    }

    private static async Task<MonthlyRevenueReportResponse> GetMonthlyRevenueAsync(
        HttpClient client,
        string query)
    {
        using HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/reports/monthly-revenue?{query}", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        MonthlyRevenueReportResponse? report =
            await response.Content.ReadFromJsonAsync<MonthlyRevenueReportResponse>();
        Assert.NotNull(report);
        return report;
    }

    private static async Task<OperatorAssignmentsReportResponse> GetOperatorAssignmentsAsync(
        HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/reports/operator-assignments", UriKind.Relative));
        string responseBody = await response.Content.ReadAsStringAsync();
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected OK but got {response.StatusCode}: {responseBody}");
        OperatorAssignmentsReportResponse? report =
            await response.Content.ReadFromJsonAsync<OperatorAssignmentsReportResponse>();
        Assert.NotNull(report);
        return report;
    }

    private static EmployeeRide CreateAssignment(
        Guid employeeId,
        Guid rideId,
        DateTimeOffset? deletedAt = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            RideId = rideId,
            DeletedAt = deletedAt,
        };

    private static Sale CreateSale(
        Guid buyerId,
        Guid employeeId,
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

    private static Ticket CreateTicket(
        Guid saleId,
        Guid rideId,
        string ticketCode,
        DateOnly? usageDate = null,
        TimeOnly? usageTime = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SaleId = saleId,
            RideId = rideId,
            TicketCode = ticketCode,
            UsageDate = usageDate ?? new DateOnly(2026, 12, 10),
            UsageTime = usageTime ?? new TimeOnly(10, 0),
            UnitPrice = 25.25m,
        };

    private static DateOnly GetParkDate(DateTimeOffset instant)
    {
        var parkZone = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, parkZone).DateTime);
    }

    private async Task UpdateRoleAsync(Guid employeeId, EmployeeRole role)
    {
        await using AetheriaParkDbContext db = new(_options);
        Employee employee = await db.Employees.SingleAsync(entity => entity.Id == employeeId);
        employee.Role = role;
        _ = await db.SaveChangesAsync();
    }

    private async Task<(Guid UserId, Guid EmployeeId)> CreateAdminUserAsync() =>
        await CreateUserAsync(EmployeeRole.Admin);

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
