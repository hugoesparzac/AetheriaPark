using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Rides;

[Collection(PostgreSqlCollection.Name)]
public sealed class RideEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
        RideResponse[]? rides = await listResponse.Content.ReadFromJsonAsync<RideResponse[]>();
        Assert.NotNull(rides);
        RideResponse listed = Assert.Single(rides);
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

    private sealed record RideResponse(
        Guid Id,
        string Name,
        string? Description,
        decimal TicketPrice,
        bool IsActive);
}
