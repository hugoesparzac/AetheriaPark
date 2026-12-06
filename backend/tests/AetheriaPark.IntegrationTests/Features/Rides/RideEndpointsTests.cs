using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.IntegrationTests.Features.Rides;

[Collection(PostgreSqlCollection.Name)]
public sealed class RideEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task PostRide_CreatesRide_AndGetListReturnsIt()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "  Montaña Rusa  ",
                Description = "  Clásica  ",
                TicketPrice = 150m,
                IsActive = true,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        RideResponse? created = await createResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Montaña Rusa", created.Name);
        Assert.Equal("Clásica", created.Description);
        Assert.Equal(150m, created.TicketPrice);
        Assert.True(created.IsActive);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<RideResponse>? rides = await listResponse.Content.ReadFromJsonAsync<PagedResult<RideResponse>>();
        Assert.NotNull(rides);
        RideResponse listed = Assert.Single(rides.Items);
        Assert.Equal(created.Id, listed.Id);
        Assert.Equal("Montaña Rusa", listed.Name);
    }

    [Fact]
    public async Task GetRideById_ReturnsEntry_AndNotFoundForUnknownId()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = false,
            });
        RideResponse? created = await createResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(created);

        // Act
        HttpResponseMessage foundResponse = await client.GetAsync(
            new Uri($"/api/rides/{created.Id}", UriKind.Relative));
        HttpResponseMessage missingResponse = await client.GetAsync(
            new Uri($"/api/rides/{Guid.CreateVersion7()}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, foundResponse.StatusCode);
        RideResponse? found = await foundResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(found);
        Assert.Equal(created.Id, found.Id);
        Assert.Equal("Montaña Rusa", found.Name);
        Assert.Equal("Clásica", found.Description);
        Assert.Equal(150m, found.TicketPrice);
        Assert.False(found.IsActive);

        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        ProblemDetails? problem = await missingResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("La atracción no existe.", problem.Detail);
    }

    [Fact]
    public async Task PostRide_ReturnsConflict_ForDuplicateNameIgnoringCaseAndWhitespace()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage firstResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        // Act
        HttpResponseMessage duplicateResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "  montaña rusa  ",
                Description = "Otra",
                TicketPrice = 200m,
                IsActive = true,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(
            "application/problem+json",
            duplicateResponse.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem =
            await duplicateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Nombre duplicado", problem.Title);
        Assert.Equal("Ya existe una atracción con ese nombre.", problem.Detail);

        PagedResult<RideResponse>? rides = await listResponse.Content.ReadFromJsonAsync<PagedResult<RideResponse>>();
        Assert.NotNull(rides);
        RideResponse listed = Assert.Single(rides.Items);
        Assert.Equal("Montaña Rusa", listed.Name);
    }

    [Fact]
    public async Task PutRide_UpdatesDetailsAndStatus_AndCatalogReflectsChange()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });
        RideResponse? created = await createResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(created);

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/rides/{created.Id}",
            new
            {
                Name = "Montaña Rusa Extrema",
                Description = "Renovada",
                TicketPrice = 199.99m,
                IsActive = false,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        RideResponse? updated = await updateResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Montaña Rusa Extrema", updated.Name);
        Assert.Equal("Renovada", updated.Description);
        Assert.Equal(199.99m, updated.TicketPrice);
        Assert.False(updated.IsActive);

        PagedResult<RideResponse>? rides = await listResponse.Content.ReadFromJsonAsync<PagedResult<RideResponse>>();
        Assert.NotNull(rides);
        RideResponse listed = Assert.Single(rides.Items);
        Assert.Equal(updated.Id, listed.Id);
        Assert.Equal("Montaña Rusa Extrema", listed.Name);
        Assert.False(listed.IsActive);
    }

    [Fact]
    public async Task PutRide_ReturnsNotFound_ForUnknownRide()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        var unknownId = Guid.CreateVersion7();

        // Act
        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/rides/{unknownId}",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Atracción no encontrada", problem.Title);
        Assert.Equal("La atracción no existe.", problem.Detail);
    }

    [Fact]
    public async Task DeleteRide_RemovesRideFromCatalog_AndFreesNameForReuse()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });
        RideResponse? created = await createResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(created);

        // Act
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/rides/{created.Id}", UriKind.Relative));
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/rides", UriKind.Relative));
        HttpResponseMessage recreateResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "montaña rusa",
                Description = "Nueva",
                TicketPrice = 180m,
                IsActive = true,
            });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        PagedResult<RideResponse>? rides = await listResponse.Content.ReadFromJsonAsync<PagedResult<RideResponse>>();
        Assert.NotNull(rides);
        Assert.Empty(rides.Items);
        Assert.Equal(HttpStatusCode.Created, recreateResponse.StatusCode);

        await using AetheriaParkDbContext db = new(_options);
        Ride softDeleted = await db.Rides
            .IgnoreQueryFilters()
            .SingleAsync(ride => ride.Id == created.Id);
        Assert.NotNull(softDeleted.DeletedAt);
    }

    [Fact]
    public async Task DeleteRide_SoftDeletesSchedulesAndAssignments()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        (Guid _, Guid employeeId) = await CreateRideOperatorUserAsync();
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

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri($"/api/rides/{rideId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using AetheriaParkDbContext dbAssert = new(_options);
        Ride rideAssert = await dbAssert.Rides
            .IgnoreQueryFilters()
            .SingleAsync(ride => ride.Id == rideId);
        RideSchedule scheduleAssert = await dbAssert.RideSchedules
            .IgnoreQueryFilters()
            .SingleAsync(schedule => schedule.Id == scheduleId);
        EmployeeRide assignmentAssert = await dbAssert.EmployeeRides
            .IgnoreQueryFilters()
            .SingleAsync(assignment => assignment.RideId == rideId);
        Assert.NotNull(rideAssert.DeletedAt);
        Assert.NotNull(scheduleAssert.DeletedAt);
        Assert.NotNull(assignmentAssert.DeletedAt);
    }

    [Fact]
    public async Task DeleteRide_ReturnsNotFound_ForUnknownRide()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        var unknownId = Guid.CreateVersion7();

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri($"/api/rides/{unknownId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Atracción no encontrada", problem.Title);
        Assert.Equal("La atracción no existe.", problem.Detail);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Database_RejectsNonPositiveTicketPrice(decimal price)
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Precio inválido",
            TicketPrice = price,
            IsActive = true,
        };
        _ = db.Rides.Add(ride);

        // Act
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(act);
        Assert.Contains(
            "ck_rides_ticket_price_positive",
            exception.InnerException?.Message ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RideMutations_AttributeCreatedAndUpdatedBy_ToAuthenticatedAdmin()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        Guid adminUserId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            adminUserId = await db.Users
                .Where(user => user.Username == "admin")
                .Select(user => user.Id)
                .SingleAsync();
        }

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });
        RideResponse? created = await createResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(created);
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/rides/{created.Id}",
            new
            {
                Name = "Montaña Rusa",
                Description = "Renovada",
                TicketPrice = 180m,
                IsActive = false,
            });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/rides/{created.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // Assert
        await using AetheriaParkDbContext dbAssert = new(_options);
        Ride persisted = await dbAssert.Rides
            .IgnoreQueryFilters()
            .SingleAsync(ride => ride.Id == created.Id);
        Assert.Equal(adminUserId, persisted.CreatedBy);
        Assert.Equal(adminUserId, persisted.UpdatedBy);
        Assert.NotNull(persisted.DeletedAt);
    }

    [Fact]
    public async Task GetRides_RideOperator_ReturnsOnlyAssignedRides()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid assignedId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride assigned = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            };
            Ride unassigned = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Carrusel",
                TicketPrice = 80m,
                IsActive = true,
            };
            db.Rides.AddRange(assigned, unassigned);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = assigned.Id,
            });
            _ = await db.SaveChangesAsync();
            assignedId = assigned.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PagedResult<RideResponse>? rides = await response.Content.ReadFromJsonAsync<PagedResult<RideResponse>>();
        Assert.NotNull(rides);
        RideResponse ride = Assert.Single(rides.Items);
        Assert.Equal(assignedId, ride.Id);
        Assert.Equal("Montaña Rusa", ride.Name);
    }

    [Fact]
    public async Task GetRide_RideOperatorAssignedRide_ReturnsRide()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid assignedId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride assigned = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            };
            _ = db.Rides.Add(assigned);
            _ = db.EmployeeRides.Add(new EmployeeRide
            {
                Id = Guid.CreateVersion7(),
                EmployeeId = employeeId,
                RideId = assigned.Id,
            });
            _ = await db.SaveChangesAsync();
            assignedId = assigned.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/rides/{assignedId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        RideResponse? ride = await response.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(ride);
        Assert.Equal(assignedId, ride.Id);
        Assert.Equal("Montaña Rusa", ride.Name);
        Assert.Equal(150m, ride.TicketPrice);
    }

    [Fact]
    public async Task GetRide_RideOperatorUnassigned_Returns403Problem()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Guid unassignedId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride unassigned = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Carrusel",
                TicketPrice = 80m,
                IsActive = true,
            };
            _ = db.Rides.Add(unassigned);
            _ = await db.SaveChangesAsync();
            unassignedId = unassigned.Id;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/rides/{unassignedId}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Acceso denegado", problem.Title);
        Assert.Equal((int)HttpStatusCode.Forbidden, problem.Status);
    }

    [Fact]
    public async Task UpdateRide_RideOperatorAssignedRide_PersistsChanges()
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
                Description = "Clásica",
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
            $"/api/rides/{rideId}",
            new
            {
                Name = "Montaña Rusa Extrema",
                Description = "Renovada",
                TicketPrice = 199.99m,
                IsActive = false,
            });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        RideResponse? rideResponse = await response.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(rideResponse);
        Assert.Equal("Montaña Rusa Extrema", rideResponse.Name);
        Assert.Equal(199.99m, rideResponse.TicketPrice);
        Assert.False(rideResponse.IsActive);
        await using AetheriaParkDbContext dbAssert = new(_options);
        Ride persisted = await dbAssert.Rides.SingleAsync(ride => ride.Id == rideId);
        Assert.Equal("Montaña Rusa Extrema", persisted.Name);
        Assert.Equal(199.99m, persisted.TicketPrice);
        Assert.False(persisted.IsActive);
        Assert.Equal(userId, persisted.UpdatedBy);
    }

    [Fact]
    public async Task UpdateRide_RideOperatorDuplicateName_Returns409AndLeavesUnchanged()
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
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            };
            Ride other = new()
            {
                Id = Guid.CreateVersion7(),
                Name = "Carrusel",
                TicketPrice = 80m,
                IsActive = true,
            };
            db.Rides.AddRange(ride, other);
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
            $"/api/rides/{rideId}",
            new
            {
                Name = "  CARRUSEL  ",
                Description = "Renovada",
                TicketPrice = 200m,
                IsActive = false,
            });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Nombre duplicado", problem.Title);
        await using AetheriaParkDbContext dbAssert = new(_options);
        Ride persisted = await dbAssert.Rides.SingleAsync(ride => ride.Id == rideId);
        Assert.Equal("Montaña Rusa", persisted.Name);
        Assert.Equal("Clásica", persisted.Description);
        Assert.Equal(150m, persisted.TicketPrice);
        Assert.True(persisted.IsActive);
    }

    [Theory]
    [InlineData("GET", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "RideOperator", HttpStatusCode.OK)]
    [InlineData("GET_ID", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET_ID", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("POST", null, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("PUT", null, HttpStatusCode.Unauthorized)]
    [InlineData("PUT", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", null, HttpStatusCode.Unauthorized)]
    [InlineData("DELETE", "RideOperator", HttpStatusCode.Forbidden)]
    public async Task RidesEndpoints_ReturnUnauthorizedWithoutToken_AndRestrictRideOperator(
        string method,
        string? role,
        HttpStatusCode expectedStatus)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        string path = method switch
        {
            "GET" or "POST" => "/api/rides",
            "GET_ID" or "PUT" or "DELETE" => $"/api/rides/{Guid.CreateVersion7()}",
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null),
        };
        HttpMethod httpMethod = method == "GET_ID" ? HttpMethod.Get : new HttpMethod(method);
        using HttpRequestMessage request = new(
            httpMethod,
            new Uri(path, UriKind.Relative));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });
        }

        if (role is not null)
        {
            (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateTokenForRole(role, userId, employeeId));
        }

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(0, await db.Rides.CountAsync());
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

    [Fact]
    public async Task PutRide_ReturnsConflict_WhenNameBelongsToAnotherRide()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage firstResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = "Clásica",
                TicketPrice = 150m,
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        HttpResponseMessage secondResponse = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Carrusel",
                Description = "Familiar",
                TicketPrice = 80m,
                IsActive = true,
            });
        RideResponse? second = await secondResponse.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(second);

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/rides/{second.Id}",
            new
            {
                Name = "  montaña rusa  ",
                Description = "Familiar",
                TicketPrice = 80m,
                IsActive = true,
            });

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        ProblemDetails? problem = await updateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Nombre duplicado", problem.Title);
        Assert.Equal("Ya existe una atracción con ese nombre.", problem.Detail);
    }

    [Fact]
    public async Task Database_RejectsCaseInsensitiveDuplicateActiveRideName()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Ride first = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 100m,
            IsActive = true,
        };
        _ = db.Rides.Add(first);
        _ = await db.SaveChangesAsync();
        Ride second = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "MONTAÑA RUSA",
            TicketPrice = 100m,
            IsActive = true,
        };
        _ = db.Rides.Add(second);

        // Act
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(act);
        Assert.Contains(
            "ux_rides_name_active",
            exception.InnerException?.Message ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RideRepository_TranslatesUniqueViolation_ToNameConflict()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        using IServiceScope firstScope = factory.Services.CreateScope();
        IRideRepository firstRepository =
            firstScope.ServiceProvider.GetRequiredService<IRideRepository>();
        Ride first = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Montaña Rusa",
            TicketPrice = 100m,
            IsActive = true,
        };
        await firstRepository.AddAsync(first, CancellationToken.None);
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        using IServiceScope secondScope = factory.Services.CreateScope();
        IRideRepository secondRepository =
            secondScope.ServiceProvider.GetRequiredService<IRideRepository>();
        Ride second = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "MONTAÑA RUSA",
            TicketPrice = 100m,
            IsActive = true,
        };
        await secondRepository.AddAsync(second, CancellationToken.None);

        // Act
        Func<Task> act = () => secondRepository.SaveChangesAsync(CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<RideNameUniqueViolationException>(act);
    }

    [Fact]
    public async Task RideRepository_TranslatesConcurrencyConflict_ToUpdateConflict()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        using IServiceScope firstScope = factory.Services.CreateScope();
        IRideRepository firstRepository =
            firstScope.ServiceProvider.GetRequiredService<IRideRepository>();
        Ride created = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 100m,
            IsActive = true,
        };
        await firstRepository.AddAsync(created, CancellationToken.None);
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        Ride first = await firstRepository.FindByIdAsync(created.Id, CancellationToken.None)
            ?? throw new InvalidOperationException("Ride was not persisted.");
        using IServiceScope secondScope = factory.Services.CreateScope();
        IRideRepository secondRepository =
            secondScope.ServiceProvider.GetRequiredService<IRideRepository>();
        Ride second = await secondRepository.FindByIdAsync(created.Id, CancellationToken.None)
            ?? throw new InvalidOperationException("Ride was not persisted.");
        first.Name = "Carrusel actualizado";
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        second.Name = "Carrusel tardío";

        // Act
        Func<Task> act = () => secondRepository.SaveChangesAsync(CancellationToken.None);

        // Assert
        RideUpdateConflictException exception =
            await Assert.ThrowsAsync<RideUpdateConflictException>(act);
        Assert.IsType<DbUpdateConcurrencyException>(exception.InnerException);
    }

    public static IEnumerable<object[]> InvalidRides()
    {
        yield return
        [
            "",
            "Clásica",
            150m,
            "Name",
            "El nombre de la atracción es obligatorio.",
        ];
        yield return
        [
            new string('n', 101),
            "",
            150m,
            "Name",
            "El nombre de la atracción es demasiado largo.",
        ];
        yield return
        [
            "Montaña Rusa",
            new string('d', 501),
            150m,
            "Description",
            "La descripción es demasiado larga.",
        ];
        yield return
        [
            "Montaña Rusa",
            "",
            0m,
            "TicketPrice",
            "El precio debe ser mayor que cero.",
        ];
        yield return
        [
            "Montaña Rusa",
            "",
            -5m,
            "TicketPrice",
            "El precio debe ser mayor que cero.",
        ];
        yield return
        [
            "Montaña Rusa",
            "",
            10.999m,
            "TicketPrice",
            "El precio debe tener como máximo dos decimales.",
        ];
    }

    [Theory]
    [MemberData(nameof(InvalidRides))]
    public async Task PostRide_ReturnsSpanishValidationProblem_AndCatalogUnchanged_ForInvalidFields(
        string name,
        string? description,
        decimal price,
        string expectedField,
        string expectedMessage)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = name,
                Description = description,
                TicketPrice = price,
                IsActive = true,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/rides", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        KeyValuePair<string, string[]> fieldErrors = problem.Errors.Single(error =>
            error.Key.Equals(expectedField, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(expectedMessage, fieldErrors.Value);

        PagedResult<RideResponse>? rides = await listResponse.Content.ReadFromJsonAsync<PagedResult<RideResponse>>();
        Assert.NotNull(rides);
        Assert.Empty(rides.Items);
    }

    [Fact]
    public async Task GetRideOptions_ReturnsFullCatalogForAdmin()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage firstCreate = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Carrusel",
                Description = (string?)null,
                TicketPrice = 80m,
                IsActive = true,
            });
        HttpResponseMessage secondCreate = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = "Montaña Rusa",
                Description = (string?)null,
                TicketPrice = 150m,
                IsActive = false,
            });
        Assert.Equal(HttpStatusCode.Created, firstCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondCreate.StatusCode);
        RideResponse? first = await firstCreate.Content.ReadFromJsonAsync<RideResponse>();
        RideResponse? second = await secondCreate.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(first);
        Assert.NotNull(second);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/rides/options", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        List<RideOptionResponse>? options =
            await response.Content.ReadFromJsonAsync<List<RideOptionResponse>>();
        Assert.NotNull(options);
        Assert.Equal(
            ["Carrusel", "Montaña Rusa"],
            options.Select(option => option.Name));
        Assert.Contains(options, option => option.Id == first.Id);
        Assert.Contains(options, option => option.Id == second.Id);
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

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);

    private sealed record RideResponse(
        Guid Id,
        string Name,
        string? Description,
        decimal TicketPrice,
        bool IsActive);
}
