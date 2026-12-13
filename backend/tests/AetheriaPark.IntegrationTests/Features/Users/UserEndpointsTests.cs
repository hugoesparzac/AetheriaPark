using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Business.Features.Users;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Users;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task UserEndpoints_CreateAndList_ExposeEmployeeRoleTrimmedUsernameActiveLastSignIn_WithoutPasswordData_AndLoginIgnoresCaseWhitespace()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse employee = await CreateRideOperatorAsync(client);

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "  grace.admin  ",
                Password = "Segura1!",
                IsActive = true,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/users", UriKind.Relative));
        HttpResponseMessage loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = "  GRACE.ADMIN  ", Password = "Segura1!" });
        HttpResponseMessage listAfterLoginResponse = await client.GetAsync(
            new Uri("/api/users", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        UserResponse? created =
            await createResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(employee.Id, created.EmployeeId);
        Assert.Equal("Grace Hopper", created.EmployeeName);
        Assert.Equal("RideOperator", created.Role);
        Assert.Equal("grace.admin", created.Username);
        Assert.True(created.IsActive);
        Assert.Null(created.LastLoginAt);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        PagedResult<UserResponse>? users =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<UserResponse>>();
        Assert.NotNull(users);
        UserResponse listed = Assert.Single(
            users.Items,
            user => user.Id == created.Id);
        Assert.Equal(employee.Id, listed.EmployeeId);
        Assert.Equal("Grace Hopper", listed.EmployeeName);
        Assert.Equal("RideOperator", listed.Role);
        Assert.Equal("grace.admin", listed.Username);
        Assert.True(listed.IsActive);
        Assert.Null(listed.LastLoginAt);
        string listJson = await listResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", listJson, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        LoginPayload? login = await loginResponse.Content.ReadFromJsonAsync<LoginPayload>();
        Assert.NotNull(login);
        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        Assert.Equal("Grace Hopper", login.EmployeeName);
        Assert.Equal("RideOperator", login.Role);

        PagedResult<UserResponse>? usersAfterLogin =
            await listAfterLoginResponse.Content.ReadFromJsonAsync<PagedResult<UserResponse>>();
        Assert.NotNull(usersAfterLogin);
        UserResponse relisted = Assert.Single(
            usersAfterLogin.Items,
            user => user.Id == created.Id);
        Assert.NotNull(relisted.LastLoginAt);
    }

    [Fact]
    public async Task UserEndpoints_CreateRejectsInvalidCredentialsDuplicateUsernameExistingAccountAndUnknownEmployee_WithSpanishFeedback_NoChanges()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse firstEmployee = await CreateRideOperatorAsync(
            client,
            "Grace",
            "Hopper",
            "EMP-USER-101",
            "grace.first@example.com");
        EmployeeResponse secondEmployee = await CreateRideOperatorAsync(
            client,
            "Alan",
            "Turing",
            "EMP-USER-102",
            "alan.turing@example.com");
        HttpResponseMessage createdResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = firstEmployee.Id,
                Username = "grace.admin",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        PagedResult<UserResponse> usersBefore = await GetUsersAsync(client);
        var invalidRequests = new (string Field, string Value, string Message)[]
        {
            (nameof(UserCreateRequest.Username), "   ", "El nombre de usuario es obligatorio."),
            (
                nameof(UserCreateRequest.Username),
                new string('a', 51),
                "El nombre de usuario no debe superar 50 caracteres."),
            (nameof(UserCreateRequest.Password), "", "La contraseña es obligatoria."),
            (
                nameof(UserCreateRequest.Password),
                "Ab1!",
                "La contraseña debe tener al menos 8 caracteres."),
            (
                nameof(UserCreateRequest.Password),
                "Abcdefg1",
                "La contraseña debe incluir al menos un carácter especial."),
            (
                nameof(UserCreateRequest.Password),
                $"Aa1!{new string('a', 125)}",
                "La contraseña no debe superar 128 caracteres."),
        };
        List<(HttpResponseMessage Response, string Field, string Message)> invalidResponses = [];

        // Act
        foreach ((string field, string value, string message) in invalidRequests)
        {
            object payload = field == nameof(UserCreateRequest.Username)
                ? new
                {
                    EmployeeId = secondEmployee.Id,
                    Username = value,
                    Password = "Segura1!",
                    IsActive = true,
                }
                : new
                {
                    EmployeeId = secondEmployee.Id,
                    Username = "alan.turing",
                    Password = value,
                    IsActive = true,
                };
            HttpResponseMessage response = await client.PostAsJsonAsync("/api/users", payload);
            invalidResponses.Add((response, field, message));
        }

        HttpResponseMessage duplicateUsernameResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = secondEmployee.Id,
                Username = "  GRACE.ADMIN  ",
                Password = "Segura1!",
                IsActive = true,
            });
        HttpResponseMessage existingAccountResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = firstEmployee.Id,
                Username = "grace.other",
                Password = "Segura1!",
                IsActive = true,
            });
        HttpResponseMessage unknownEmployeeResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = Guid.CreateVersion7(),
                Username = "unknown.employee",
                Password = "Segura1!",
                IsActive = true,
            });
        PagedResult<UserResponse> usersAfter = await GetUsersAsync(client);

        // Assert
        foreach ((HttpResponseMessage response, string field, string message) in invalidResponses)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType);
            ValidationProblemDetails? problem =
                await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal("Datos inválidos", problem.Title);
            KeyValuePair<string, string[]> fieldErrors = problem.Errors.Single(error =>
                error.Key.Equals(field, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(message, fieldErrors.Value);
        }

        Assert.Equal(HttpStatusCode.Conflict, duplicateUsernameResponse.StatusCode);
        ProblemDetails? duplicateProblem =
            await duplicateUsernameResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(duplicateProblem);
        Assert.Equal("Usuario duplicado", duplicateProblem.Title);
        Assert.Equal(
            "Ya existe una cuenta con ese nombre de usuario.",
            duplicateProblem.Detail);

        Assert.Equal(HttpStatusCode.Conflict, existingAccountResponse.StatusCode);
        ProblemDetails? employeeAccountProblem =
            await existingAccountResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(employeeAccountProblem);
        Assert.Equal("Cuenta duplicada", employeeAccountProblem.Title);
        Assert.Equal(
            "El empleado ya tiene una cuenta de acceso.",
            employeeAccountProblem.Detail);

        Assert.Equal(HttpStatusCode.BadRequest, unknownEmployeeResponse.StatusCode);
        ProblemDetails? unknownEmployeeProblem =
            await unknownEmployeeResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(unknownEmployeeProblem);
        Assert.Equal("Empleado inválido", unknownEmployeeProblem.Title);
        Assert.Equal(
            "El empleado no existe o fue eliminado.",
            unknownEmployeeProblem.Detail);

        Assert.Equal(
            usersBefore.Items
                .OrderBy(user => user.Username, StringComparer.Ordinal)
                .Select(user => new
                {
                    user.Id,
                    user.EmployeeId,
                    user.Username,
                    user.IsActive,
                    user.LastLoginAt,
                }),
            usersAfter.Items
                .OrderBy(user => user.Username, StringComparer.Ordinal)
                .Select(user => new
                {
                    user.Id,
                    user.EmployeeId,
                    user.Username,
                    user.IsActive,
                    user.LastLoginAt,
                }));
    }

    [Fact]
    public async Task UserEndpoints_UpdateCredentialsAndStatus_ReflectImmediately_AndKeepEmployeeFixed()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse firstEmployee = await CreateRideOperatorAsync(
            client,
            "Grace",
            "Hopper",
            "EMP-USER-201",
            "grace.update@example.com");
        EmployeeResponse secondEmployee = await CreateRideOperatorAsync(
            client,
            "Alan",
            "Turing",
            "EMP-USER-202",
            "alan.update@example.com");
        HttpResponseMessage createdResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = firstEmployee.Id,
                Username = "grace.admin",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        UserResponse? created = await createdResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(created);

        // Act
        HttpResponseMessage keepPasswordResponse = await client.PutAsJsonAsync(
            $"/api/users/{created.Id}",
            new
            {
                EmployeeId = secondEmployee.Id,
                Username = "  grace.updated  ",
                Password = (string?)null,
                IsActive = true,
            });
        UserResponse? kept = await keepPasswordResponse.Content.ReadFromJsonAsync<UserResponse>();
        HttpResponseMessage oldPasswordLoginResponse = await LoginAsync(
            client,
            "  GRACE.UPDATED  ",
            "Segura1!",
            "10.10.0.1");
        HttpResponseMessage replacePasswordResponse = await client.PutAsJsonAsync(
            $"/api/users/{created.Id}",
            new
            {
                Username = "grace.updated",
                Password = "NuevaSegura1!",
                IsActive = true,
            });
        UserResponse? replaced =
            await replacePasswordResponse.Content.ReadFromJsonAsync<UserResponse>();
        HttpResponseMessage oldPasswordAfterReplaceResponse = await LoginAsync(
            client,
            "grace.updated",
            "Segura1!",
            "10.10.0.2");
        HttpResponseMessage newPasswordResponse = await LoginAsync(
            client,
            "grace.updated",
            "NuevaSegura1!",
            "10.10.0.3");
        HttpResponseMessage deactivateResponse = await client.PatchAsJsonAsync(
            $"/api/users/{created.Id}/status",
            new { IsActive = false });
        UserResponse? deactivated =
            await deactivateResponse.Content.ReadFromJsonAsync<UserResponse>();
        PagedResult<UserResponse> usersAfterDeactivate = await GetUsersAsync(client);
        HttpResponseMessage deactivatedLoginResponse = await LoginAsync(
            client,
            "grace.updated",
            "NuevaSegura1!",
            "10.10.0.4");
        HttpResponseMessage reactivateResponse = await client.PatchAsJsonAsync(
            $"/api/users/{created.Id}/status",
            new { IsActive = true });
        UserResponse? reactivated =
            await reactivateResponse.Content.ReadFromJsonAsync<UserResponse>();
        PagedResult<UserResponse> usersAfterReactivate = await GetUsersAsync(client);
        HttpResponseMessage reactivatedLoginResponse = await LoginAsync(
            client,
            "grace.updated",
            "NuevaSegura1!",
            "10.10.0.5");

        // Assert
        Assert.Equal(HttpStatusCode.OK, keepPasswordResponse.StatusCode);
        Assert.NotNull(kept);
        Assert.Equal(firstEmployee.Id, kept.EmployeeId);
        Assert.Equal("Grace Hopper", kept.EmployeeName);
        Assert.Equal("RideOperator", kept.Role);
        Assert.Equal("grace.updated", kept.Username);
        Assert.True(kept.IsActive);
        Assert.Equal(HttpStatusCode.OK, oldPasswordLoginResponse.StatusCode);

        Assert.Equal(HttpStatusCode.OK, replacePasswordResponse.StatusCode);
        Assert.NotNull(replaced);
        Assert.Equal(firstEmployee.Id, replaced.EmployeeId);
        Assert.Equal("grace.updated", replaced.Username);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPasswordAfterReplaceResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newPasswordResponse.StatusCode);

        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);
        Assert.NotNull(deactivated);
        Assert.False(deactivated.IsActive);
        UserResponse listedAfterDeactivate = Assert.Single(
            usersAfterDeactivate.Items,
            user => user.Id == created.Id);
        Assert.False(listedAfterDeactivate.IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, deactivatedLoginResponse.StatusCode);

        Assert.Equal(HttpStatusCode.OK, reactivateResponse.StatusCode);
        Assert.NotNull(reactivated);
        Assert.True(reactivated.IsActive);
        UserResponse listedAfterReactivate = Assert.Single(
            usersAfterReactivate.Items,
            user => user.Id == created.Id);
        Assert.True(listedAfterReactivate.IsActive);
        Assert.Equal(HttpStatusCode.OK, reactivatedLoginResponse.StatusCode);
    }

    [Fact]
    public async Task UserEndpoints_PreventSelfDeactivationAndSelfRemoval_WithSpanishConflict()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        PagedResult<UserResponse> usersBefore = await GetUsersAsync(client);
        UserResponse adminAccount = Assert.Single(
            usersBefore.Items,
            user => user.Username == "admin");

        // Act
        HttpResponseMessage deactivateResponse = await client.PutAsJsonAsync(
            $"/api/users/{adminAccount.Id}",
            new
            {
                Username = "admin",
                Password = (string?)null,
                IsActive = false,
            });
        HttpResponseMessage statusResponse = await client.PatchAsJsonAsync(
            $"/api/users/{adminAccount.Id}/status",
            new { IsActive = false });
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/users/{adminAccount.Id}", UriKind.Relative));
        PagedResult<UserResponse> usersAfter = await GetUsersAsync(client);
        HttpResponseMessage loginResponse = await LoginAsync(
            client,
            "admin",
            "ChangeMe123!",
            "10.20.0.1");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, deactivateResponse.StatusCode);
        ProblemDetails? deactivateProblem =
            await deactivateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(deactivateProblem);
        Assert.Equal("Operación no permitida", deactivateProblem.Title);
        Assert.Equal(
            "No puedes desactivar tu propia cuenta de acceso.",
            deactivateProblem.Detail);

        Assert.Equal(HttpStatusCode.Conflict, statusResponse.StatusCode);
        ProblemDetails? statusProblem =
            await statusResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(statusProblem);
        Assert.Equal("Operación no permitida", statusProblem.Title);
        Assert.Equal(
            "No puedes desactivar tu propia cuenta de acceso.",
            statusProblem.Detail);

        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);
        ProblemDetails? deleteProblem =
            await deleteResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(deleteProblem);
        Assert.Equal("Operación no permitida", deleteProblem.Title);
        Assert.Equal(
            "No puedes eliminar tu propia cuenta de acceso.",
            deleteProblem.Detail);

        UserResponse persistedAdmin = Assert.Single(
            usersAfter.Items,
            user => user.Id == adminAccount.Id);
        Assert.True(persistedAdmin.IsActive);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
    }

    [Fact]
    public async Task UserEndpoints_DeactivationAndRemoval_BlockLoginAndRevokeExistingTokensImmediately()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient adminClient = factory.CreateClient();
        await AuthenticateAsAdminAsync(adminClient);
        EmployeeResponse employee = await CreateRideOperatorAsync(
            adminClient,
            "Grace",
            "Hopper",
            "EMP-USER-301",
            "grace.session@example.com");
        HttpResponseMessage createdResponse = await adminClient.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "session.user",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        UserResponse? created = await createdResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(created);
        HttpResponseMessage loginResponse = await LoginAsync(
            adminClient,
            "session.user",
            "Segura1!",
            "10.30.0.1");
        LoginPayload? login = await loginResponse.Content.ReadFromJsonAsync<LoginPayload>();
        Assert.NotNull(login);
        using HttpClient operatorClient = factory.CreateClient();
        operatorClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);
        HttpResponseMessage meBefore =
            await operatorClient.GetAsync(new Uri("/api/auth/me", UriKind.Relative));

        // Act
        HttpResponseMessage deactivateResponse = await adminClient.PatchAsJsonAsync(
            $"/api/users/{created.Id}/status",
            new { IsActive = false });
        HttpResponseMessage meAfterDeactivate =
            await operatorClient.GetAsync(new Uri("/api/auth/me", UriKind.Relative));
        HttpResponseMessage loginAfterDeactivate = await LoginAsync(
            adminClient,
            "session.user",
            "Segura1!",
            "10.30.0.2");
        HttpResponseMessage reactivateResponse = await adminClient.PatchAsJsonAsync(
            $"/api/users/{created.Id}/status",
            new { IsActive = true });
        HttpResponseMessage reloginResponse = await LoginAsync(
            adminClient,
            "session.user",
            "Segura1!",
            "10.30.0.3");
        LoginPayload? relogin = await reloginResponse.Content.ReadFromJsonAsync<LoginPayload>();
        Assert.NotNull(relogin);
        operatorClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", relogin.Token);
        HttpResponseMessage deleteResponse = await adminClient.DeleteAsync(
            new Uri($"/api/users/{created.Id}", UriKind.Relative));
        HttpResponseMessage meAfterRemoval =
            await operatorClient.GetAsync(new Uri("/api/auth/me", UriKind.Relative));
        HttpResponseMessage loginAfterRemoval = await LoginAsync(
            adminClient,
            "session.user",
            "Segura1!",
            "10.30.0.4");
        PagedResult<UserResponse> usersAfter = await GetUsersAsync(adminClient);

        // Assert
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, meBefore.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterDeactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, loginAfterDeactivate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reactivateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reloginResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterRemoval.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, loginAfterRemoval.StatusCode);
        Assert.DoesNotContain(usersAfter.Items, user => user.Id == created.Id);
    }

    [Fact]
    public async Task UserEndpoints_EmployeeRoleChange_AppliesImmediatelyToExistingTokens()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient adminClient = factory.CreateClient();
        await AuthenticateAsAdminAsync(adminClient);
        EmployeeResponse employee = await CreateRideOperatorAsync(
            adminClient,
            "Grace",
            "Hopper",
            "EMP-USER-401",
            "grace.role@example.com");
        HttpResponseMessage createdResponse = await adminClient.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "role.user",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        UserResponse? created = await createdResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(created);
        HttpResponseMessage loginResponse = await LoginAsync(
            adminClient,
            "role.user",
            "Segura1!",
            "10.40.0.1");
        LoginPayload? login = await loginResponse.Content.ReadFromJsonAsync<LoginPayload>();
        Assert.NotNull(login);
        using HttpClient operatorClient = factory.CreateClient();
        operatorClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);
        HttpResponseMessage beforeRoleChange = await operatorClient.GetAsync(
            new Uri("/api/users", UriKind.Relative));

        // Act
        HttpResponseMessage updateEmployeeResponse = await adminClient.PutAsJsonAsync(
            $"/api/employees/{employee.Id}",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-USER-401",
                Email = "grace.role@example.com",
                Phone = (string?)null,
                Role = "Admin",
                RideIds = Array.Empty<Guid>(),
            });
        HttpResponseMessage afterRoleChange = await operatorClient.GetAsync(
            new Uri("/api/users", UriKind.Relative));
        HttpResponseMessage profileResponse = await operatorClient.GetAsync(
            new Uri("/api/auth/me", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, beforeRoleChange.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updateEmployeeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, afterRoleChange.StatusCode);
        PagedResult<UserResponse>? users =
            await afterRoleChange.Content.ReadFromJsonAsync<PagedResult<UserResponse>>();
        Assert.NotNull(users);
        UserResponse listed = Assert.Single(users.Items, user => user.Id == created.Id);
        Assert.Equal("Admin", listed.Role);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        CurrentUserPayload? profile =
            await profileResponse.Content.ReadFromJsonAsync<CurrentUserPayload>();
        Assert.NotNull(profile);
        Assert.Equal("Grace Hopper", profile.EmployeeName);
        Assert.Equal("Admin", profile.Role);
    }

    [Fact]
    public async Task UserEndpoints_RemovalFreesUsernameAndEmployee_WithoutDeletingEmployee()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse employee = await CreateRideOperatorAsync(
            client,
            "Grace",
            "Hopper",
            "EMP-USER-501",
            "grace.reuse@example.com");
        HttpResponseMessage firstCreateResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "reuse.user",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, firstCreateResponse.StatusCode);
        UserResponse? firstUser = await firstCreateResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(firstUser);

        // Act
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/users/{firstUser.Id}", UriKind.Relative));
        PagedResult<UserResponse> usersAfterRemoval = await GetUsersAsync(client);
        HttpResponseMessage employeesResponse = await client.GetAsync(
            new Uri("/api/employees", UriKind.Relative));
        HttpResponseMessage secondCreateResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "  reuse.user  ",
                Password = "NuevaSegura1!",
                IsActive = true,
            });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.DoesNotContain(usersAfterRemoval.Items, user => user.Id == firstUser.Id);
        Assert.Equal(HttpStatusCode.OK, employeesResponse.StatusCode);
        PagedResult<EmployeeResponse>? employees =
            await employeesResponse.Content.ReadFromJsonAsync<PagedResult<EmployeeResponse>>();
        Assert.NotNull(employees);
        EmployeeResponse persistedEmployee = Assert.Single(
            employees.Items,
            candidate => candidate.Id == employee.Id);
        Assert.Equal("EMP-USER-501", persistedEmployee.DocumentNumber);

        Assert.Equal(HttpStatusCode.Created, secondCreateResponse.StatusCode);
        UserResponse? secondUser = await secondCreateResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(secondUser);
        Assert.NotEqual(firstUser.Id, secondUser.Id);
        Assert.Equal(employee.Id, secondUser.EmployeeId);
        Assert.Equal("reuse.user", secondUser.Username);
        Assert.True(secondUser.IsActive);
    }

    [Fact]
    public async Task UserEndpoints_ReturnNotFound_ForUnknownAccountOnUpdateStatusAndDelete()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        var unknownId = Guid.CreateVersion7();

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/users/{unknownId}",
            new
            {
                Username = "unknown.user",
                Password = (string?)null,
                IsActive = true,
            });
        HttpResponseMessage statusResponse = await client.PatchAsJsonAsync(
            $"/api/users/{unknownId}/status",
            new { IsActive = false });
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/users/{unknownId}", UriKind.Relative));

        // Assert
        foreach (HttpResponseMessage response in new[]
        {
            updateResponse,
            statusResponse,
            deleteResponse,
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            ProblemDetails? problem =
                await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal("Cuenta no encontrada", problem.Title);
            Assert.Equal("La cuenta de acceso no existe.", problem.Detail);
        }
    }

    [Fact]
    public async Task UserEndpoints_UpdateRejectsDuplicateUsername_AndKeepsAccountUnchanged()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse firstEmployee = await CreateRideOperatorAsync(
            client,
            "Grace",
            "Hopper",
            "EMP-USER-701",
            "grace.duplicate@example.com");
        EmployeeResponse secondEmployee = await CreateRideOperatorAsync(
            client,
            "Alan",
            "Turing",
            "EMP-USER-702",
            "alan.duplicate@example.com");
        HttpResponseMessage firstCreateResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = firstEmployee.Id,
                Username = "grace.admin",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, firstCreateResponse.StatusCode);
        HttpResponseMessage secondCreateResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = secondEmployee.Id,
                Username = "alan.admin",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, secondCreateResponse.StatusCode);
        UserResponse? secondUser =
            await secondCreateResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(secondUser);

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/users/{secondUser.Id}",
            new
            {
                Username = "  GRACE.ADMIN  ",
                Password = (string?)null,
                IsActive = true,
            });
        PagedResult<UserResponse> usersAfter = await GetUsersAsync(client);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        ProblemDetails? problem =
            await updateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Usuario duplicado", problem.Title);
        Assert.Equal("Ya existe una cuenta con ese nombre de usuario.", problem.Detail);
        UserResponse persisted = Assert.Single(usersAfter.Items, user => user.Id == secondUser.Id);
        Assert.Equal("alan.admin", persisted.Username);
    }

    [Fact]
    public async Task UserEndpoints_CreateRejectsUsernameOfDeactivatedAccount()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse firstEmployee = await CreateRideOperatorAsync(
            client,
            "Grace",
            "Hopper",
            "EMP-USER-801",
            "grace.deactivated@example.com");
        EmployeeResponse secondEmployee = await CreateRideOperatorAsync(
            client,
            "Alan",
            "Turing",
            "EMP-USER-802",
            "alan.deactivated@example.com");
        HttpResponseMessage firstCreateResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = firstEmployee.Id,
                Username = "grace.admin",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, firstCreateResponse.StatusCode);
        UserResponse? firstUser =
            await firstCreateResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(firstUser);
        HttpResponseMessage deactivateResponse = await client.PatchAsJsonAsync(
            $"/api/users/{firstUser.Id}/status",
            new { IsActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        // Act
        HttpResponseMessage duplicateResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = secondEmployee.Id,
                Username = "  GRACE.ADMIN  ",
                Password = "Segura1!",
                IsActive = true,
            });
        PagedResult<UserResponse> usersAfter = await GetUsersAsync(client);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        ProblemDetails? problem =
            await duplicateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Usuario duplicado", problem.Title);
        Assert.Equal("Ya existe una cuenta con ese nombre de usuario.", problem.Detail);
        Assert.DoesNotContain(usersAfter.Items, user => user.EmployeeId == secondEmployee.Id);
    }

    [Fact]
    public async Task UserEndpoints_RejectNullAndIncompleteBodies_WithBadRequest()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        var unknownId = Guid.CreateVersion7();
        using StringContent nullCreateBody = new("null", Encoding.UTF8, "application/json");
        using StringContent nullUpdateBody = new("null", Encoding.UTF8, "application/json");
        using StringContent nullStatusBody = new("null", Encoding.UTF8, "application/json");
        using StringContent incompleteCreateBody = new("{}", Encoding.UTF8, "application/json");
        using StringContent incompleteUpdateBody = new("{}", Encoding.UTF8, "application/json");
        using StringContent missingStatusUpdateBody = new(
            "{\"Username\":\"valid.user\",\"Password\":null}",
            Encoding.UTF8,
            "application/json");
        using StringContent incompleteStatusBody = new("{}", Encoding.UTF8, "application/json");

        // Act
        HttpResponseMessage nullCreateResponse = await client.PostAsync(
            new Uri("/api/users", UriKind.Relative),
            nullCreateBody);
        HttpResponseMessage nullUpdateResponse = await client.PutAsync(
            new Uri($"/api/users/{unknownId}", UriKind.Relative),
            nullUpdateBody);
        HttpResponseMessage nullStatusResponse = await client.PatchAsync(
            new Uri($"/api/users/{unknownId}/status", UriKind.Relative),
            nullStatusBody);
        HttpResponseMessage incompleteCreateResponse = await client.PostAsync(
            new Uri("/api/users", UriKind.Relative),
            incompleteCreateBody);
        HttpResponseMessage incompleteUpdateResponse = await client.PutAsync(
            new Uri($"/api/users/{unknownId}", UriKind.Relative),
            incompleteUpdateBody);
        HttpResponseMessage missingStatusUpdateResponse = await client.PutAsync(
            new Uri($"/api/users/{unknownId}", UriKind.Relative),
            missingStatusUpdateBody);
        HttpResponseMessage incompleteStatusResponse = await client.PatchAsync(
            new Uri($"/api/users/{unknownId}/status", UriKind.Relative),
            incompleteStatusBody);

        // Assert
        foreach (HttpResponseMessage response in new[]
        {
            nullCreateResponse,
            nullUpdateResponse,
            nullStatusResponse,
            incompleteCreateResponse,
            incompleteUpdateResponse,
            missingStatusUpdateResponse,
            incompleteStatusResponse,
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        ValidationProblemDetails? nullProblem =
            await nullCreateResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(nullProblem);
        Assert.Equal("Datos inválidos", nullProblem.Title);
        Assert.Contains(nullProblem.Errors, error => error.Key == "request");

        ValidationProblemDetails? incompleteCreateProblem =
            await incompleteCreateResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(incompleteCreateProblem);
        Assert.Contains(
            incompleteCreateProblem.Errors,
            error => error.Key.Equals(
                nameof(UserCreateRequest.IsActive),
                StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            incompleteCreateProblem.Errors,
            error => error.Key.Equals(
                nameof(UserCreateRequest.Username),
                StringComparison.OrdinalIgnoreCase));

        ValidationProblemDetails? incompleteUpdateProblem =
            await incompleteUpdateResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(incompleteUpdateProblem);
        Assert.Contains(
            incompleteUpdateProblem.Errors,
            error => error.Key.Equals(
                nameof(UserUpdateRequest.IsActive),
                StringComparison.OrdinalIgnoreCase));

        ValidationProblemDetails? missingStatusUpdateProblem =
            await missingStatusUpdateResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(missingStatusUpdateProblem);
        KeyValuePair<string, string[]> updateStatusError = Assert.Single(
            missingStatusUpdateProblem.Errors,
            error => error.Key.Equals(
                nameof(UserUpdateRequest.IsActive),
                StringComparison.OrdinalIgnoreCase));
        Assert.Contains("El estado de la cuenta es obligatorio.", updateStatusError.Value);

        ValidationProblemDetails? incompleteStatusProblem =
            await incompleteStatusResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(incompleteStatusProblem);
        KeyValuePair<string, string[]> statusError = Assert.Single(
            incompleteStatusProblem.Errors,
            error => error.Key.Equals(
                nameof(UserStatusRequest.IsActive),
                StringComparison.OrdinalIgnoreCase));
        Assert.Contains("El estado de la cuenta es obligatorio.", statusError.Value);
    }

    [Fact]
    public async Task UserEndpoints_EmployeeRemoval_RevokesExistingOperatorTokenImmediately()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient adminClient = factory.CreateClient();
        await AuthenticateAsAdminAsync(adminClient);
        EmployeeResponse employee = await CreateRideOperatorAsync(
            adminClient,
            "Grace",
            "Hopper",
            "EMP-USER-901",
            "grace.employee.removal@example.com");
        HttpResponseMessage createdResponse = await adminClient.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "removed.employee.user",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        HttpResponseMessage loginResponse = await LoginAsync(
            adminClient,
            "removed.employee.user",
            "Segura1!",
            "10.60.0.1");
        LoginPayload? login = await loginResponse.Content.ReadFromJsonAsync<LoginPayload>();
        Assert.NotNull(login);
        using HttpClient operatorClient = factory.CreateClient();
        operatorClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);
        HttpResponseMessage meBefore =
            await operatorClient.GetAsync(new Uri("/api/auth/me", UriKind.Relative));

        // Act
        HttpResponseMessage deleteEmployeeResponse = await adminClient.DeleteAsync(
            new Uri($"/api/employees/{employee.Id}", UriKind.Relative));
        HttpResponseMessage meAfter =
            await operatorClient.GetAsync(new Uri("/api/auth/me", UriKind.Relative));
        HttpResponseMessage loginAfter = await LoginAsync(
            adminClient,
            "removed.employee.user",
            "Segura1!",
            "10.60.0.2");

        // Assert
        Assert.Equal(HttpStatusCode.OK, meBefore.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleteEmployeeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, meAfter.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, loginAfter.StatusCode);
    }

    [Theory]
    [InlineData("GET", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("POST", null, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("PUT", null, HttpStatusCode.Unauthorized)]
    [InlineData("PUT", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("PATCH", null, HttpStatusCode.Unauthorized)]
    [InlineData("PATCH", "RideOperator", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", null, HttpStatusCode.Unauthorized)]
    [InlineData("DELETE", "RideOperator", HttpStatusCode.Forbidden)]
    public async Task UserEndpoints_ReturnUnauthorizedAndForbidden_WithoutExposingOrChangingAccounts(
    string method,
    string? role,
    HttpStatusCode expectedStatus)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient adminClient = factory.CreateClient();
        await AuthenticateAsAdminAsync(adminClient);
        EmployeeResponse employee = await CreateRideOperatorAsync(
            adminClient,
            "Grace",
            "Hopper",
            "EMP-USER-601",
            "grace.auth@example.com");
        HttpResponseMessage createdResponse = await adminClient.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = employee.Id,
                Username = "console.operator",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        UserResponse? created = await createdResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(created);
        string? token = null;
        if (role is not null)
        {
            HttpResponseMessage loginResponse = await LoginAsync(
                adminClient,
                "console.operator",
                "Segura1!",
                "10.50.0.1");
            LoginPayload? login = await loginResponse.Content.ReadFromJsonAsync<LoginPayload>();
            Assert.NotNull(login);
            token = login.Token;
        }

        using HttpClient requestClient = factory.CreateClient();
        if (token is not null)
        {
            requestClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        string path = method switch
        {
            "GET" or "POST" => "/api/users",
            "PUT" or "DELETE" => $"/api/users/{created.Id}",
            _ => $"/api/users/{created.Id}/status",
        };
        using HttpRequestMessage request = new(
            new HttpMethod(method),
            new Uri(path, UriKind.Relative));
        request.Content = method switch
        {
            "POST" => JsonContent.Create(new
            {
                EmployeeId = employee.Id,
                Username = "blocked.user",
                Password = "Segura1!",
                IsActive = true,
            }),
            "PUT" => JsonContent.Create(new
            {
                Username = "console.operator",
                Password = (string?)null,
                IsActive = true,
            }),
            "PATCH" => JsonContent.Create(new { IsActive = false }),
            _ => null,
        };
        int usersBefore;
        int employeesBefore;
        await using (AetheriaParkDbContext beforeDb = new(_options))
        {
            usersBefore = await beforeDb.Users.CountAsync();
            employeesBefore = await beforeDb.Employees.CountAsync();
        }

        // Act
        HttpResponseMessage response = await requestClient.SendAsync(request);
        string responseBody = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.DoesNotContain("console.operator", responseBody, StringComparison.OrdinalIgnoreCase);
        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(usersBefore, await db.Users.CountAsync());
        Assert.Equal(employeesBefore, await db.Employees.CountAsync());
        User persisted = await db.Users.SingleAsync(user => user.Id == created.Id);
        Assert.Equal("console.operator", persisted.Username);
        Assert.True(persisted.IsActive);
        Assert.Null(persisted.DeletedAt);
    }

    [Fact]
    public async Task GetAvailableEmployees_ExcludesEmployeesWithAccounts()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        EmployeeResponse withAccount = await CreateRideOperatorAsync(
            client,
            documentNumber: "EMP-AVAIL-001",
            email: "with.account@example.com");
        EmployeeResponse withoutAccount = await CreateRideOperatorAsync(
            client,
            "Ada",
            "Byron",
            "EMP-AVAIL-002",
            "ada.byron@example.com");
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/users",
            new
            {
                EmployeeId = withAccount.Id,
                Username = "with.account",
                Password = "Segura1!",
                IsActive = true,
            });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/users/available-employees", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        List<EmployeeOptionResponse>? employees =
            await response.Content.ReadFromJsonAsync<List<EmployeeOptionResponse>>();
        Assert.NotNull(employees);
        EmployeeOptionResponse option = Assert.Single(employees);
        Assert.Equal(withoutAccount.Id, option.Id);
        Assert.Equal("Ada Byron", option.Name);
        Assert.Equal("RideOperator", option.Role);
    }

    private static async Task<HttpResponseMessage> LoginAsync(
                            HttpClient client,
                            string username,
                            string password,
                            string ipAddress)
    {
        using HttpRequestMessage request = new(
            HttpMethod.Post,
            new Uri("/api/auth/login", UriKind.Relative))
        {
            Content = JsonContent.Create(new { Username = username, Password = password }),
        };
        _ = request.Headers.TryAddWithoutValidation("X-Test-Remote-IP", ipAddress);
        return await client.SendAsync(request);
    }

    private static async Task<PagedResult<UserResponse>> GetUsersAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/users", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PagedResult<UserResponse>? users = await response.Content.ReadFromJsonAsync<PagedResult<UserResponse>>();
        Assert.NotNull(users);
        return users;
    }

    private static async Task<EmployeeResponse> CreateRideOperatorAsync(
        HttpClient client,
        string firstName = "Grace",
        string lastName = "Hopper",
        string documentNumber = "EMP-USER-001",
        string email = "grace.hopper@example.com")
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = firstName,
                LastName = lastName,
                DocumentNumber = documentNumber,
                Email = email,
                Phone = (string?)null,
                Role = "RideOperator",
                RideIds = Array.Empty<Guid>(),
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        EmployeeResponse? employee =
            await response.Content.ReadFromJsonAsync<EmployeeResponse>();
        Assert.NotNull(employee);
        return employee;
    }

    private static async Task AuthenticateAsAdminAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = "admin", Password = "ChangeMe123!" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        LoginPayload? login = await response.Content.ReadFromJsonAsync<LoginPayload>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);
    }

    private sealed record LoginPayload(string Token, string EmployeeName, string Role);

    private sealed record CurrentUserPayload(string EmployeeName, string Role);
}
