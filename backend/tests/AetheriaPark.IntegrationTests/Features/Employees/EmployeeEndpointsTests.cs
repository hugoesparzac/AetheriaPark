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

namespace AetheriaPark.IntegrationTests.Features.Employees;

[Collection(PostgreSqlCollection.Name)]
public sealed class EmployeeEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task EmployeesEndpoints_CreateRideOperatorWithRides_AndDirectoryListsDetails()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        RideResponse mountain = await CreateRideAsync(client, "Montaña Rusa", 150m);

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "  Grace  ",
                LastName = "  Hopper  ",
                DocumentNumber = "  EMP-001  ",
                Email = "  GRACE@EXAMPLE.COM  ",
                Phone = "  555-0100  ",
                Role = "RideOperator",
                RideIds = new[] { mountain.Id, carousel.Id },
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        EmployeeResponse? created =
            await createResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Grace", created.FirstName);
        Assert.Equal("Hopper", created.LastName);
        Assert.Equal("EMP-001", created.DocumentNumber);
        Assert.Equal("grace@example.com", created.Email);
        Assert.Equal("555-0100", created.Phone);
        Assert.Equal("RideOperator", created.Role);
        Assert.Equal(2, created.AssignedRides.Length);
        Assert.Contains(
            created.AssignedRides,
            ride => ride.RideId == carousel.Id && ride.RideName == "Carrusel");
        Assert.Contains(
            created.AssignedRides,
            ride => ride.RideId == mountain.Id && ride.RideName == "Montaña Rusa");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        EmployeeResponse listed = Assert.Single(
            employees.Items,
            employee => employee.Id == created.Id);
        Assert.Equal("Grace", listed.FirstName);
        Assert.Equal("Hopper", listed.LastName);
        Assert.Equal("EMP-001", listed.DocumentNumber);
        Assert.Equal("grace@example.com", listed.Email);
        Assert.Equal("555-0100", listed.Phone);
        Assert.Equal("RideOperator", listed.Role);
        Assert.Equal(2, listed.AssignedRides.Length);
        Assert.Contains(
            listed.AssignedRides,
            ride => ride.RideId == carousel.Id && ride.RideName == "Carrusel");
        Assert.Contains(
            listed.AssignedRides,
            ride => ride.RideId == mountain.Id && ride.RideName == "Montaña Rusa");
    }

    [Fact]
    public async Task EmployeesEndpoints_RejectDuplicateDocumentOrEmail_WithSpanishConflictAndNoDirectoryChange()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage firstResponse = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-100",
                Email = "grace@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        EmployeeResponse? first =
            await firstResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(first);

        // Act
        HttpResponseMessage duplicateDocumentResponse = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "  emp-100  ",
                Email = "new@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        HttpResponseMessage duplicateEmailResponse = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-101",
                Email = "  GRACE@EXAMPLE.COM  ",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicateDocumentResponse.StatusCode);
        Assert.Equal(
            "application/problem+json",
            duplicateDocumentResponse.Content.Headers.ContentType?.MediaType);
        ProblemDetails? documentProblem =
            await duplicateDocumentResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(documentProblem);
        Assert.Equal("Documento duplicado", documentProblem.Title);
        Assert.Equal(
            "Ya existe un empleado con ese número de documento.",
            documentProblem.Detail);

        Assert.Equal(HttpStatusCode.Conflict, duplicateEmailResponse.StatusCode);
        Assert.Equal(
            "application/problem+json",
            duplicateEmailResponse.Content.Headers.ContentType?.MediaType);
        ProblemDetails? emailProblem =
            await duplicateEmailResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(emailProblem);
        Assert.Equal("Correo duplicado", emailProblem.Title);
        Assert.Equal(
            "Ya existe un empleado con ese correo electrónico.",
            emailProblem.Detail);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        Assert.Contains(employees.Items, employee => employee.Id == first.Id);
        Assert.DoesNotContain(employees.Items, employee => employee.DocumentNumber == "EMP-101");
        Assert.DoesNotContain(employees.Items, employee => employee.Email == "new@example.com");
    }

    [Fact]
    public async Task EmployeesEndpoints_RejectAdminAssignmentsAndUnknownOrRemovedRides_WithSpanishFeedback()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse activeRide = await CreateRideAsync(client, "Carrusel", 80m);
        RideResponse removedRide = await CreateRideAsync(client, "Montaña Rusa", 150m);
        HttpResponseMessage deleteRideResponse = await client.DeleteAsync(
            new Uri($"/api/rides/{removedRide.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, deleteRideResponse.StatusCode);

        // Act
        HttpResponseMessage adminAssignmentResponse = await PostEmployeeAsync(
            client,
            documentNumber: "EMP-200",
            email: "admin.assign@example.com",
            role: "Admin",
            rideIds: [activeRide.Id]);
        HttpResponseMessage unknownRideResponse = await PostEmployeeAsync(
            client,
            documentNumber: "EMP-201",
            email: "unknown.ride@example.com",
            role: "RideOperator",
            rideIds: [Guid.CreateVersion7()]);
        HttpResponseMessage removedRideResponse = await PostEmployeeAsync(
            client,
            documentNumber: "EMP-202",
            email: "removed.ride@example.com",
            role: "RideOperator",
            rideIds: [removedRide.Id]);
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, adminAssignmentResponse.StatusCode);
        Assert.Equal(
            "application/problem+json",
            adminAssignmentResponse.Content.Headers.ContentType?.MediaType);
        ProblemDetails? adminProblem =
            await adminAssignmentResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(adminProblem);
        Assert.Equal("Asignación inválida", adminProblem.Title);
        Assert.Equal(
            "Un administrador no puede tener atracciones asignadas.",
            adminProblem.Detail);

        Assert.Equal(HttpStatusCode.BadRequest, unknownRideResponse.StatusCode);
        ProblemDetails? unknownProblem =
            await unknownRideResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(unknownProblem);
        Assert.Equal("Asignación inválida", unknownProblem.Title);
        Assert.Equal(
            "Una o más atracciones seleccionadas no existen o fueron eliminadas.",
            unknownProblem.Detail);

        Assert.Equal(HttpStatusCode.BadRequest, removedRideResponse.StatusCode);
        ProblemDetails? removedProblem =
            await removedRideResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(removedProblem);
        Assert.Equal("Asignación inválida", removedProblem.Title);
        Assert.Equal(
            "Una o más atracciones seleccionadas no existen o fueron eliminadas.",
            removedProblem.Detail);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        Assert.DoesNotContain(
            employees.Items,
            employee => employee.DocumentNumber is "EMP-200" or "EMP-201" or "EMP-202");
    }

    [Fact]
    public async Task EmployeesEndpoints_UpdateEmployeeAndAssignments_AndDirectoryReflectsChanges()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        RideResponse mountain = await CreateRideAsync(client, "Montaña Rusa", 150m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-300",
            email: "grace.update@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                FirstName = "  Grace B.  ",
                LastName = "  Hopper  ",
                DocumentNumber = "  EMP-301  ",
                Email = "  GRACE.UPDATED@EXAMPLE.COM  ",
                Phone = "  555-0200  ",
                Role = "RideOperator",
                RideIds = new[] { mountain.Id },
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        EmployeeResponse? updated =
            await updateResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Grace B.", updated.FirstName);
        Assert.Equal("Hopper", updated.LastName);
        Assert.Equal("EMP-301", updated.DocumentNumber);
        Assert.Equal("grace.updated@example.com", updated.Email);
        Assert.Equal("555-0200", updated.Phone);
        Assert.Equal("RideOperator", updated.Role);
        EmployeeRideResponse assigned = Assert.Single(updated.AssignedRides);
        Assert.Equal(mountain.Id, assigned.RideId);
        Assert.Equal("Montaña Rusa", assigned.RideName);
        Assert.DoesNotContain(
            updated.AssignedRides,
            ride => ride.RideId == carousel.Id);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        EmployeeResponse listed = Assert.Single(
            employees.Items,
            employee => employee.Id == created.Id);
        Assert.Equal("Grace B.", listed.FirstName);
        Assert.Equal("Hopper", listed.LastName);
        Assert.Equal("EMP-301", listed.DocumentNumber);
        Assert.Equal("grace.updated@example.com", listed.Email);
        Assert.Equal("555-0200", listed.Phone);
        Assert.Equal("RideOperator", listed.Role);
        EmployeeRideResponse listedAssignment = Assert.Single(listed.AssignedRides);
        Assert.Equal(mountain.Id, listedAssignment.RideId);
        Assert.Equal("Montaña Rusa", listedAssignment.RideName);
        Assert.DoesNotContain(
            listed.AssignedRides,
            ride => ride.RideId == carousel.Id);
    }

    [Fact]
    public async Task EmployeesEndpoints_ClearAssignments_WhenRoleChangesToAdmin()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-400",
            email: "grace.admin@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-400",
                Email = "grace.admin@example.com",
                Phone = (string?)null,
                Role = "Admin",
                RideIds = Array.Empty<Guid>(),
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        EmployeeResponse? updated =
            await updateResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Admin", updated.Role);
        Assert.Empty(updated.AssignedRides);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        EmployeeResponse listed = Assert.Single(
            employees.Items,
            employee => employee.Id == created.Id);
        Assert.Equal("Admin", listed.Role);
        Assert.Empty(listed.AssignedRides);

        await using AetheriaParkDbContext db = new(_options);
        EmployeeRide assignment = Assert.Single(
            await db.EmployeeRides
                .IgnoreQueryFilters()
                .Where(candidate => candidate.EmployeeId == created.Id)
                .ToListAsync());
        Assert.NotNull(assignment.DeletedAt);
    }

    [Fact]
    public async Task EmployeesEndpoints_ReAddPreviouslyRemovedRideAssignment()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-500",
            email: "grace.readd@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);
        HttpResponseMessage removeResponse = await client.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-500",
                Email = "grace.readd@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        Assert.Equal(HttpStatusCode.OK, removeResponse.StatusCode);

        // Act
        HttpResponseMessage readdResponse = await client.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-500",
                Email = "grace.readd@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = new[] { carousel.Id },
            });

        // Assert
        Assert.Equal(HttpStatusCode.OK, readdResponse.StatusCode);
        EmployeeResponse? readded =
            await readdResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(readded);
        EmployeeRideResponse assigned = Assert.Single(readded.AssignedRides);
        Assert.Equal(carousel.Id, assigned.RideId);
        Assert.Equal("Carrusel", assigned.RideName);

        await using AetheriaParkDbContext db = new(_options);
        List<EmployeeRide> assignments = await db.EmployeeRides
            .IgnoreQueryFilters()
            .Where(candidate => candidate.EmployeeId == created.Id)
            .ToListAsync();
        Assert.Equal(2, assignments.Count);
        _ = Assert.Single(
            assignments,
            assignment => assignment.DeletedAt == null);
        _ = Assert.Single(
            assignments,
            assignment => assignment.DeletedAt != null);
    }

    [Fact]
    public async Task RideRemoval_ClearsActiveOperatorAssignments()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-600",
            email: "grace.ride.removal@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);

        // Act
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/rides/{carousel.Id}", UriKind.Relative));
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        EmployeeResponse listed = Assert.Single(
            employees.Items,
            employee => employee.Id == created.Id);
        Assert.Empty(listed.AssignedRides);

        await using AetheriaParkDbContext db = new(_options);
        EmployeeRide assignment = Assert.Single(
            await db.EmployeeRides
                .IgnoreQueryFilters()
                .Where(candidate => candidate.EmployeeId == created.Id
                    && candidate.RideId == carousel.Id)
                .ToListAsync());
        Assert.NotNull(assignment.DeletedAt);
    }

    [Fact]
    public async Task EmployeeRemoval_RevokesLinkedUser_AndAllowsDocumentAndEmailReuse()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-700",
            email: "grace.remove@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);
        var userId = Guid.CreateVersion7();
        await using (AetheriaParkDbContext db = new(_options))
        {
            User user = new()
            {
                Id = userId,
                EmployeeId = created.Id,
                Username = "grace.remove",
                PasswordHash = "hash",
                IsActive = true,
            };
            _ = db.Users.Add(user);
            _ = await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/employees/{created.Id}", UriKind.Relative));
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));
        HttpResponseMessage recreateResponse = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-700",
                Email = "grace.remove@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        Assert.DoesNotContain(employees.Items, employee => employee.Id == created.Id);
        Assert.Equal(HttpStatusCode.Created, recreateResponse.StatusCode);

        await using AetheriaParkDbContext assertDb = new(_options);
        Employee removedEmployee = await assertDb.Employees
            .IgnoreQueryFilters()
            .SingleAsync(employee => employee.Id == created.Id);
        Assert.NotNull(removedEmployee.DeletedAt);
        User removedUser = await assertDb.Users
            .IgnoreQueryFilters()
            .SingleAsync(user => user.Id == userId);
        Assert.NotNull(removedUser.DeletedAt);
        EmployeeRide assignment = await assertDb.EmployeeRides
            .IgnoreQueryFilters()
            .SingleAsync(candidate => candidate.EmployeeId == created.Id
                && candidate.RideId == carousel.Id);
        Assert.NotNull(assignment.DeletedAt);
    }

    [Fact]
    public async Task EmployeeMutations_AttributeAuditFields_ToAuthenticatedAdmin()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse firstRide = await CreateRideAsync(client, "Carrusel", 80m);
        RideResponse secondRide = await CreateRideAsync(client, "Montaña Rusa", 150m);
        Guid adminUserId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            adminUserId = await db.Users
                .Where(user => user.Username == "admin")
                .Select(user => user.Id)
                .SingleAsync();
        }

        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-800",
            email: "grace.audit@example.com",
            role: "RideOperator",
            rideIds: [firstRide.Id]);

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                FirstName = "Grace Audit",
                LastName = "Hopper",
                DocumentNumber = "EMP-800",
                Email = "grace.audit@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = new[] { secondRide.Id },
            });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/employees/{created.Id}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        await using AetheriaParkDbContext assertDb = new(_options);
        Employee removedEmployee = await assertDb.Employees
            .IgnoreQueryFilters()
            .SingleAsync(employee => employee.Id == created.Id);
        Assert.Equal(adminUserId, removedEmployee.CreatedBy);
        Assert.Equal(adminUserId, removedEmployee.UpdatedBy);
        Assert.NotNull(removedEmployee.DeletedAt);

        List<EmployeeRide> assignments = await assertDb.EmployeeRides
            .IgnoreQueryFilters()
            .Where(assignment => assignment.EmployeeId == created.Id)
            .ToListAsync();
        Assert.Equal(2, assignments.Count);
        foreach (EmployeeRide assignment in assignments)
        {
            Assert.Equal(adminUserId, assignment.CreatedBy);
            Assert.Equal(adminUserId, assignment.UpdatedBy);
            Assert.NotNull(assignment.DeletedAt);
        }
    }

    [Theory]
    [InlineData("GET", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("POST", null, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("PUT", null, HttpStatusCode.Unauthorized)]
    [InlineData("PUT", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", null, HttpStatusCode.Unauthorized)]
    [InlineData("DELETE", "RideOperator", HttpStatusCode.Forbidden)]
    public async Task EmployeesEndpoints_ReturnUnauthorizedWithoutToken_AndForbiddenForRideOperator(
        string method,
        string? role,
        HttpStatusCode expectedStatus)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        string path = method is "GET" or "POST"
            ? "/api/employees"
            : $"/api/employees/{Guid.CreateVersion7()}";
        using HttpRequestMessage request = new(
            new HttpMethod(method),
            new Uri(path, UriKind.Relative));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-900",
                Email = "grace.auth@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        }

        Guid? userId = null;
        Guid? employeeId = null;
        if (role is not null)
        {
            (Guid createdUserId, Guid createdEmployeeId) = await CreateRideOperatorUserAsync();
            userId = createdUserId;
            employeeId = createdEmployeeId;
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateTokenForRole(role, userId.Value, employeeId.Value));
        }

        int employeesBefore;
        int rideAssignmentsBefore;
        int usersBefore;
        await using (AetheriaParkDbContext beforeDb = new(_options))
        {
            employeesBefore = await beforeDb.Employees.CountAsync();
            rideAssignmentsBefore = await beforeDb.EmployeeRides.CountAsync();
            usersBefore = await beforeDb.Users.CountAsync();
        }

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(employeesBefore, await db.Employees.CountAsync());
        Assert.Equal(rideAssignmentsBefore, await db.EmployeeRides.CountAsync());
        Assert.Equal(usersBefore, await db.Users.CountAsync());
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
    public async Task EmployeesEndpoints_RejectSelfRemovalAndSelfDemotion()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        Guid adminEmployeeId;
        await using (AetheriaParkDbContext db = new(_options))
        {
            adminEmployeeId = await db.Users
                .Where(user => user.Username == "admin")
                .Select(user => user.EmployeeId)
                .SingleAsync();
        }

        // Act
        HttpResponseMessage demotionResponse = await client.PutAsJsonAsync(
            $"/api/employees/{adminEmployeeId}",
            new
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "ADMIN-001",
                Email = "admin@aetheria.park",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        HttpResponseMessage removalResponse = await client.DeleteAsync(
            new Uri($"/api/employees/{adminEmployeeId}", UriKind.Relative));
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, demotionResponse.StatusCode);
        ProblemDetails? demotionProblem =
            await demotionResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(demotionProblem);
        Assert.Equal("Cambio de rol no permitido", demotionProblem.Title);
        Assert.Equal(
            "No puedes cambiar tu propio rol de administrador a operador de atracciones.",
            demotionProblem.Detail);

        Assert.Equal(HttpStatusCode.Conflict, removalResponse.StatusCode);
        ProblemDetails? removalProblem =
            await removalResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(removalProblem);
        Assert.Equal("Operación no permitida", removalProblem.Title);
        Assert.Equal(
            "No puedes eliminar tu propio registro de empleado.",
            removalProblem.Detail);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        EmployeeResponse admin = Assert.Single(
            employees.Items,
            employee => employee.Id == adminEmployeeId);
        Assert.Equal("Admin", admin.Role);

        await using AetheriaParkDbContext assertDb = new(_options);
        Employee persistedAdmin = await assertDb.Employees
            .SingleAsync(employee => employee.Id == adminEmployeeId);
        Assert.Null(persistedAdmin.DeletedAt);
        Assert.Equal(EmployeeRole.Admin, persistedAdmin.Role);
    }

    [Fact]
    public async Task EmployeesEndpoints_GetById_ReturnsEmployeeAndNotFound()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-950",
            email: "grace.byid@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);

        // Act
        HttpResponseMessage foundResponse = await client.GetAsync(
            new Uri($"/api/employees/{created.Id}", UriKind.Relative));
        HttpResponseMessage missingResponse = await client.GetAsync(
            new Uri($"/api/employees/{Guid.CreateVersion7()}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, foundResponse.StatusCode);
        EmployeeResponse? found =
            await foundResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(found);
        Assert.Equal(created.Id, found.Id);
        Assert.Equal("EMP-950", found.DocumentNumber);
        Assert.Equal("grace.byid@example.com", found.Email);
        Assert.Equal("RideOperator", found.Role);
        EmployeeRideResponse assigned = Assert.Single(found.AssignedRides);
        Assert.Equal(carousel.Id, assigned.RideId);
        Assert.Equal("Carrusel", assigned.RideName);

        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        ProblemDetails? problem =
            await missingResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Empleado no encontrado", problem.Title);
        Assert.Equal("El empleado no existe.", problem.Detail);
    }

    [Theory]
    [InlineData("document")]
    [InlineData("email")]
    public async Task Database_RejectsDuplicateActiveEmployeeIdentifiers_IgnoringCase(string field)
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Employee first = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-CASE",
            Email = "case@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        _ = db.Employees.Add(first);
        _ = await db.SaveChangesAsync();
        Employee second = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = field == "document" ? "doc-case" : "DOC-OTHER",
            Email = field == "email" ? "CASE@EXAMPLE.COM" : "other@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        _ = db.Employees.Add(second);

        // Act
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(act);
        string expectedIndex = field == "document"
            ? "ux_employees_document_active"
            : "ux_employees_email_active";
        Assert.Contains(
            expectedIndex,
            exception.InnerException?.Message ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Database_RejectsDuplicateActiveEmployeeRideAssignment()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "DOC-ASSIGNMENT",
            Email = "assignment@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 80m,
            IsActive = true,
        };
        _ = db.Employees.Add(employee);
        _ = db.Rides.Add(ride);
        EmployeeRide firstAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = ride.Id,
        };
        _ = db.EmployeeRides.Add(firstAssignment);
        _ = await db.SaveChangesAsync();
        EmployeeRide duplicateAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = ride.Id,
        };
        _ = db.EmployeeRides.Add(duplicateAssignment);

        // Act
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(act);
        Assert.Contains(
            "ux_employee_rides_employee_ride_active",
            exception.InnerException?.Message ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmployeeUpdate_ClearsAssignments_WhenRideWasRemovedConcurrently()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);
        EmployeeResponse created = await CreateEmployeeAsync(
            client,
            documentNumber: "EMP-CONCURRENT",
            email: "grace.concurrent@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id]);
        await using (AetheriaParkDbContext db = new(_options))
        {
            Ride ride = await db.Rides.SingleAsync(candidate => candidate.Id == carousel.Id);
            ride.DeletedAt = DateTimeOffset.UtcNow;
            _ = await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/employees/{created.Id}",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-CONCURRENT",
                Email = "grace.concurrent@example.com",
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });

        // Assert
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        EmployeeResponse? updated =
            await updateResponse.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(updated);
        Assert.Empty(updated.AssignedRides);

        await using AetheriaParkDbContext assertDb = new(_options);
        EmployeeRide assignment = await assertDb.EmployeeRides
            .IgnoreQueryFilters()
            .SingleAsync(candidate => candidate.EmployeeId == created.Id
                && candidate.RideId == carousel.Id);
        Assert.NotNull(assignment.DeletedAt);
    }

    [Fact]
    public async Task EmployeesEndpoints_DeduplicatesRepeatedRideAssignments()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        RideResponse carousel = await CreateRideAsync(client, "Carrusel", 80m);

        // Act
        HttpResponseMessage response = await PostEmployeeAsync(
            client,
            documentNumber: "EMP-DEDUP",
            email: "dedup.employee@example.com",
            role: "RideOperator",
            rideIds: [carousel.Id, carousel.Id]);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        EmployeeResponse? created =
            await response.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(created);
        EmployeeRideResponse assigned = Assert.Single(created.AssignedRides);
        Assert.Equal(carousel.Id, assigned.RideId);

        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(
            1,
            await db.EmployeeRides.CountAsync(assignment =>
                assignment.EmployeeId == created.Id));
    }

    [Fact]
    public async Task EmployeeRepository_TranslatesConcurrencyConflict_ToUpdateConflict()
    {
        // Arrange
        await using AetheriaParkDbContext firstDb = new(_options);
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-CONCURRENCY",
            Email = "concurrency.employee@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        _ = firstDb.Employees.Add(employee);
        _ = await firstDb.SaveChangesAsync();
        EmployeeRepository firstRepository = new(firstDb);
        await using AetheriaParkDbContext secondDb = new(_options);
        EmployeeRepository secondRepository = new(secondDb);
        Employee first = await firstRepository.FindByIdAsync(
            employee.Id,
            CancellationToken.None)
            ?? throw new InvalidOperationException("Employee was not persisted.");
        Employee second = await secondRepository.FindByIdAsync(
            employee.Id,
            CancellationToken.None)
            ?? throw new InvalidOperationException("Employee was not persisted.");
        first.FirstName = "Grace First";
        await firstRepository.SaveChangesAsync(CancellationToken.None);
        second.FirstName = "Grace Second";

        // Act
        Func<Task> act = () => secondRepository.SaveChangesAsync(CancellationToken.None);

        // Assert
        EmployeeUpdateConflictException exception =
            await Assert.ThrowsAsync<EmployeeUpdateConflictException>(act);
        _ = Assert.IsType<DbUpdateConcurrencyException>(exception.InnerException);
    }

    [Fact]
    public async Task EmployeeRepository_TranslatesRideAssignmentUniqueViolation()
    {
        // Arrange
        await using AetheriaParkDbContext db = new(_options);
        EmployeeRepository repository = new(db);
        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "EMP-ASSIGNMENT-RACE",
            Email = "assignment.race@example.com",
            Phone = null,
            Role = EmployeeRole.RideOperator,
        };
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Carrusel",
            TicketPrice = 80m,
            IsActive = true,
        };
        _ = db.Employees.Add(employee);
        _ = db.Rides.Add(ride);
        EmployeeRide firstAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = ride.Id,
        };
        await repository.AddRideAssignmentAsync(firstAssignment, CancellationToken.None);
        await repository.SaveChangesAsync(CancellationToken.None);
        EmployeeRide duplicateAssignment = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            RideId = ride.Id,
        };
        await repository.AddRideAssignmentAsync(duplicateAssignment, CancellationToken.None);

        // Act
        Func<Task> act = () => repository.SaveChangesAsync(CancellationToken.None);

        // Assert
        _ = await Assert.ThrowsAsync<EmployeeRideUniqueViolationException>(act);
    }

    private static async Task<EmployeeResponse> CreateEmployeeAsync(
        HttpClient client,
        string documentNumber,
        string email,
        string role,
        Guid[] rideIds)
    {
        HttpResponseMessage response = await PostEmployeeAsync(
            client,
            documentNumber,
            email,
            role,
            rideIds);
        response.EnsureSuccessStatusCode();
        EmployeeResponse? employee =
            await response.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(employee);
        return employee;
    }

    private static Task<HttpResponseMessage> PostEmployeeAsync(
        HttpClient client,
        string documentNumber,
        string email,
        string role,
        Guid[] rideIds) =>
        client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = documentNumber,
                Email = email,
                Phone = (string?)null,
                Role = role,
                RideIds = rideIds,
            });

    private static async Task<RideResponse> CreateRideAsync(
        HttpClient client,
        string name,
        decimal price)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/rides",
            new
            {
                Name = name,
                Description = (string?)null,
                TicketPrice = price,
                IsActive = true,
            });
        response.EnsureSuccessStatusCode();
        RideResponse? ride = await response.Content.ReadFromJsonAsync<RideResponse>();
        Assert.NotNull(ride);
        return ride;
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

    private sealed record EmployeeResponse(
        Guid Id,
        string FirstName,
        string LastName,
        string DocumentNumber,
        string Email,
        string? Phone,
        string Role,
        EmployeeRideResponse[] AssignedRides);

    private sealed record EmployeeRideResponse(Guid RideId, string RideName);
}
