using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Features.Buyers;

[Collection(PostgreSqlCollection.Name)]
public sealed class BuyerEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task PostBuyer_CreatesBuyer_AndListReturnsPersonalAndContactDetails()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);

        // Act
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = "  Ada  ",
                LastName = "  Lovelace  ",
                DocumentNumber = "  BUY-001  ",
                Email = "  ADA@EXAMPLE.COM  ",
                Phone = "  555-0100  ",
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        BuyerResponse? created =
            await createResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Ada", created.FirstName);
        Assert.Equal("Lovelace", created.LastName);
        Assert.Equal("BUY-001", created.DocumentNumber);
        Assert.Equal("ada@example.com", created.Email);
        Assert.Equal("555-0100", created.Phone);

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        BuyerResponse[]? buyers =
            await listResponse.Content.ReadFromJsonAsync<BuyerResponse[]>();
        Assert.NotNull(buyers);
        BuyerResponse listed = Assert.Single(
            buyers,
            buyer => buyer.Id == created.Id);
        Assert.Equal("Ada", listed.FirstName);
        Assert.Equal("Lovelace", listed.LastName);
        Assert.Equal("BUY-001", listed.DocumentNumber);
        Assert.Equal("ada@example.com", listed.Email);
        Assert.Equal("555-0100", listed.Phone);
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

    private sealed record BuyerResponse(
        Guid Id,
        string FirstName,
        string LastName,
        string DocumentNumber,
        string? Email,
        string? Phone);
}
