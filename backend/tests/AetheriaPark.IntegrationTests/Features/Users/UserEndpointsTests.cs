using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Business.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Users;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
        UserResponse[]? users =
            await listResponse.Content.ReadFromJsonAsync<UserResponse[]>();
        Assert.NotNull(users);
        UserResponse listed = Assert.Single(
            users,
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

        UserResponse[]? usersAfterLogin =
            await listAfterLoginResponse.Content.ReadFromJsonAsync<UserResponse[]>();
        Assert.NotNull(usersAfterLogin);
        UserResponse relisted = Assert.Single(
            usersAfterLogin,
            user => user.Id == created.Id);
        Assert.NotNull(relisted.LastLoginAt);
    }

    private static async Task<EmployeeResponse> CreateRideOperatorAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/employees",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "EMP-USER-001",
                Email = "grace.hopper@example.com",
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
}
