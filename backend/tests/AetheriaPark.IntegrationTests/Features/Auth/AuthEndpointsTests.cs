using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Auth;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task PostLogin_ReturnsBearerTokenAndEmployeeProfile_ForActiveAdmin()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = "admin", Password = "ChangeMe123!" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        LoginResponse? payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.Token));
        Assert.Equal("Ada Lovelace", payload.EmployeeName);
        Assert.Equal("Admin", payload.Role);
    }

    [Theory]
    [InlineData("unknown", "ChangeMe123!", false)]
    [InlineData("admin", "wrong-password", false)]
    [InlineData("admin", "ChangeMe123!", true)]
    public async Task PostLogin_ReturnsGenericUnauthorized_ForUnknownPasswordOrInactiveAccount(
        string username,
        string password,
        bool deactivateAccount)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        if (deactivateAccount)
        {
            await using AetheriaParkDbContext db = new(_options);
            _ = await db.Users
                .Where(user => user.Username == username)
                .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.IsActive, false));
        }

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = username, Password = password });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Usuario o contraseña incorrectos.", problem.Detail);
    }

    [Fact]
    public async Task ProtectedProfile_ReturnsUnauthorized_WithoutBearerToken()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/auth/me", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedProfile_ReturnsEmployeeProfile_WithBearerToken()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        HttpResponseMessage loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = "admin", Password = "ChangeMe123!" });
        LoginResponse? login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Token);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/auth/me", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        CurrentUserResponse? profile = await response.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.NotNull(profile);
        Assert.Equal("Ada Lovelace", profile.EmployeeName);
        Assert.Equal("Admin", profile.Role);
    }

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);

    private sealed record CurrentUserResponse(string EmployeeName, string Role);
}
