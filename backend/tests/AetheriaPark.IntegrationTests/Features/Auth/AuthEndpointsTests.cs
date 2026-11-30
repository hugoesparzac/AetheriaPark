using System.Net;
using System.Net.Http.Json;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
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

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);
}
