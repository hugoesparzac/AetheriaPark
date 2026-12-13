using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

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
        PagedResult<BuyerResponse>? buyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        BuyerResponse listed = Assert.Single(
            buyers.Items,
            buyer => buyer.Id == created.Id);
        Assert.Equal("Ada", listed.FirstName);
        Assert.Equal("Lovelace", listed.LastName);
        Assert.Equal("BUY-001", listed.DocumentNumber);
        Assert.Equal("ada@example.com", listed.Email);
        Assert.Equal("555-0100", listed.Phone);
    }

    [Fact]
    public async Task GetBuyer_ReturnsDetails_ForExistingBuyer_AndNotFoundForUnknownOrRemoved()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "BUY-GET-001",
                Email = "ada@example.com",
                Phone = "555-0100",
            });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        BuyerResponse? created =
            await createResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(created);

        // Act
        HttpResponseMessage existingResponse = await client.GetAsync(
            new Uri($"/api/buyers/{created.Id}", UriKind.Relative));
        HttpResponseMessage unknownResponse = await client.GetAsync(
            new Uri($"/api/buyers/{Guid.CreateVersion7()}", UriKind.Relative));
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/buyers/{created.Id}", UriKind.Relative));
        HttpResponseMessage removedResponse = await client.GetAsync(
            new Uri($"/api/buyers/{created.Id}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, existingResponse.StatusCode);
        BuyerResponse? existing =
            await existingResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(existing);
        Assert.Equal(created.Id, existing.Id);
        Assert.Equal("Ada", existing.FirstName);
        Assert.Equal("Lovelace", existing.LastName);
        Assert.Equal("BUY-GET-001", existing.DocumentNumber);
        Assert.Equal("ada@example.com", existing.Email);
        Assert.Equal("555-0100", existing.Phone);

        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        ProblemDetails? unknownProblem =
            await unknownResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(unknownProblem);
        Assert.Equal("Comprador no encontrado", unknownProblem.Title);
        Assert.Equal("El comprador no existe.", unknownProblem.Detail);

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, removedResponse.StatusCode);
    }

    [Fact]
    public async Task PostBuyer_AllowsSharedEmailAcrossActiveBuyers()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);

        // Act
        HttpResponseMessage firstResponse = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "BUY-FAMILY-001",
                Email = "family@example.com",
                Phone = (string?)null,
            });
        HttpResponseMessage secondResponse = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = "Grace",
                LastName = "Lovelace",
                DocumentNumber = "BUY-FAMILY-002",
                Email = "FAMILY@EXAMPLE.COM",
                Phone = (string?)null,
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        BuyerResponse? first =
            await firstResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        BuyerResponse? second =
            await secondResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal("family@example.com", first.Email);
        Assert.Equal("family@example.com", second.Email);

        PagedResult<BuyerResponse>? buyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        Assert.Equal(2, buyers.Items.Count);
        Assert.All(buyers.Items, buyer => Assert.Equal("family@example.com", buyer.Email));
    }

    [Fact]
    public async Task PutBuyer_UpdatesDetails_AndDirectoryReflectsTrimmedNormalizedValues()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        BuyerResponse created = await CreateBuyerAsync(
            client,
            "Ada",
            "Lovelace",
            "BUY-UPD-001",
            "ada@example.com",
            "555-0100");

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/buyers/{created.Id}",
            new
            {
                FirstName = "  Grace  ",
                LastName = "  Hopper  ",
                DocumentNumber = "  BUY-UPD-002  ",
                Email = "  GRACE@EXAMPLE.COM  ",
                Phone = "  555-0200  ",
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        BuyerResponse? updated =
            await updateResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Grace", updated.FirstName);
        Assert.Equal("Hopper", updated.LastName);
        Assert.Equal("BUY-UPD-002", updated.DocumentNumber);
        Assert.Equal("grace@example.com", updated.Email);
        Assert.Equal("555-0200", updated.Phone);

        PagedResult<BuyerResponse>? buyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        BuyerResponse listed = Assert.Single(buyers.Items);
        Assert.Equal(created.Id, listed.Id);
        Assert.Equal("Grace", listed.FirstName);
        Assert.Equal("Hopper", listed.LastName);
        Assert.Equal("BUY-UPD-002", listed.DocumentNumber);
        Assert.Equal("grace@example.com", listed.Email);
        Assert.Equal("555-0200", listed.Phone);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("GET", "?search=BUY-AUTH-001")]
    [InlineData("GET", "/{id}")]
    [InlineData("POST", "")]
    [InlineData("PUT", "/{id}")]
    [InlineData("DELETE", "/{id}")]
    public async Task BuyersEndpoints_ReturnUnauthorized_ForAnonymousRequests(
        string method,
        string pathSuffix)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        Buyer seededBuyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-AUTH-001",
            Email = "ada@example.com",
            Phone = "555-0100",
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(seededBuyer);
            _ = await db.SaveChangesAsync();
        }

        string path = $"/api/buyers{pathSuffix.Replace("{id}", seededBuyer.Id.ToString(), StringComparison.Ordinal)}";
        using HttpRequestMessage request = new(
            new HttpMethod(method),
            new Uri(path, UriKind.Relative));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "BUY-AUTH-002",
                Email = "grace@example.com",
                Phone = "555-0200",
            });
        }

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("BUY-AUTH-001", body, StringComparison.Ordinal);

        await using AetheriaParkDbContext dbAssert = new(_options);
        Buyer persisted = await dbAssert.Buyers.SingleAsync();
        Assert.Equal(seededBuyer.Id, persisted.Id);
        Assert.Equal("BUY-AUTH-001", persisted.DocumentNumber);
        Assert.Null(persisted.DeletedAt);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("GET", "?search=BUY-AUTH-001")]
    [InlineData("GET", "/{id}")]
    [InlineData("POST", "")]
    [InlineData("PUT", "/{id}")]
    [InlineData("DELETE", "/{id}")]
    public async Task BuyersEndpoints_ReturnForbidden_ForRideOperator_WithoutDataExposureOrMutation(
        string method,
        string pathSuffix)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        Buyer seededBuyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "BUY-AUTH-001",
            Email = "ada@example.com",
            Phone = "555-0100",
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(seededBuyer);
            _ = await db.SaveChangesAsync();
        }

        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        string path = $"/api/buyers{pathSuffix.Replace("{id}", seededBuyer.Id.ToString(), StringComparison.Ordinal)}";
        using HttpRequestMessage request = new(
            new HttpMethod(method),
            new Uri(path, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "BUY-AUTH-002",
                Email = "grace@example.com",
                Phone = "555-0200",
            });
        }

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("BUY-AUTH-001", body, StringComparison.Ordinal);

        await using AetheriaParkDbContext dbAssert = new(_options);
        Buyer persisted = await dbAssert.Buyers.SingleAsync();
        Assert.Equal(seededBuyer.Id, persisted.Id);
        Assert.Equal("BUY-AUTH-001", persisted.DocumentNumber);
        Assert.Null(persisted.DeletedAt);
    }

    [Fact]
    public async Task BuyerMutations_RecordAuditAttribution_FromAuthenticatedAdmin()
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
            "/api/buyers",
            new
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "BUY-AUDIT-001",
                Email = "ada@example.com",
                Phone = "555-0100",
            });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        BuyerResponse? created =
            await createResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(created);
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/buyers/{created.Id}",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "BUY-AUDIT-001",
                Email = "grace@example.com",
                Phone = "555-0200",
            });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/buyers/{created.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // Assert
        await using AetheriaParkDbContext dbAssert = new(_options);
        Buyer persisted = await dbAssert.Buyers
            .IgnoreQueryFilters()
            .SingleAsync(buyer => buyer.Id == created.Id);
        Assert.Equal(adminUserId, persisted.CreatedBy);
        Assert.Equal(adminUserId, persisted.UpdatedBy);
        Assert.NotNull(persisted.DeletedAt);
    }

    [Fact]
    public async Task PutBuyer_ReturnsNotFound_ForUnknownOrRemovedBuyer()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        BuyerResponse created = await CreateBuyerAsync(
            client,
            "Ada",
            "Lovelace",
            "BUY-PUT-404-001",
            "ada@example.com",
            "555-0100");
        BuyerRequestPayload updateRequest = new(
            FirstName: "Grace",
            LastName: "Hopper",
            DocumentNumber: "BUY-PUT-404-002",
            Email: "grace@example.com",
            Phone: "555-0200");

        // Act
        HttpResponseMessage unknownResponse = await client.PutAsJsonAsync(
            $"/api/buyers/{Guid.CreateVersion7()}",
            updateRequest);
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/buyers/{created.Id}", UriKind.Relative));
        HttpResponseMessage removedResponse = await client.PutAsJsonAsync(
            $"/api/buyers/{created.Id}",
            updateRequest);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        ProblemDetails? unknownProblem =
            await unknownResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(unknownProblem);
        Assert.Equal("Comprador no encontrado", unknownProblem.Title);
        Assert.Equal("El comprador no existe.", unknownProblem.Detail);

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, removedResponse.StatusCode);
        ProblemDetails? removedProblem =
            await removedResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(removedProblem);
        Assert.Equal("Comprador no encontrado", removedProblem.Title);
        Assert.Equal("El comprador no existe.", removedProblem.Detail);
    }

    [Fact]
    public async Task DeleteBuyer_ReturnsNotFound_ForUnknownBuyer()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            new Uri($"/api/buyers/{Guid.CreateVersion7()}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Comprador no encontrado", problem.Title);
        Assert.Equal("El comprador no existe.", problem.Detail);
    }

    [Fact]
    public async Task DeleteBuyer_SoftDeletes_RemovesFromDirectory_AndFreesDocumentForReuse()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        BuyerResponse created = await CreateBuyerAsync(
            client,
            "Ada",
            "Lovelace",
            "BUY-DEL-001",
            "ada@example.com",
            "555-0100");

        // Act
        HttpResponseMessage deleteResponse = await client.DeleteAsync(
            new Uri($"/api/buyers/{created.Id}", UriKind.Relative));
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));
        HttpResponseMessage replacementResponse = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "  buy-del-001  ",
                Email = "grace@example.com",
                Phone = "555-0200",
            });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        PagedResult<BuyerResponse>? activeBuyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(activeBuyers);
        Assert.Empty(activeBuyers.Items);

        Assert.Equal(HttpStatusCode.Created, replacementResponse.StatusCode);
        BuyerResponse? replacement =
            await replacementResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(replacement);
        Assert.NotEqual(created.Id, replacement.Id);
        Assert.Equal("buy-del-001", replacement.DocumentNumber);

        await using AetheriaParkDbContext db = new(_options);
        Buyer? deleted = await db.Buyers
            .IgnoreQueryFilters()
            .SingleAsync(buyer => buyer.Id == created.Id);
        Assert.NotNull(deleted.DeletedAt);
    }

    [Fact]
    public async Task PutBuyer_ReturnsConflict_ForDuplicateActiveDocument_IgnoringCase()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        _ = await CreateBuyerAsync(
            client,
            "Ada",
            "Lovelace",
            "BUY-UPD-DUP-001",
            "ada@example.com",
            "555-0100");
        BuyerResponse secondBuyer = await CreateBuyerAsync(
            client,
            "Grace",
            "Hopper",
            "BUY-UPD-DUP-002",
            "grace@example.com",
            "555-0200");

        // Act
        HttpResponseMessage updateResponse = await client.PutAsJsonAsync(
            $"/api/buyers/{secondBuyer.Id}",
            new
            {
                FirstName = "Changed",
                LastName = "Name",
                DocumentNumber = "  buy-upd-dup-001  ",
                Email = "changed@example.com",
                Phone = "555-9999",
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        ProblemDetails? problem =
            await updateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Documento duplicado", problem.Title);
        Assert.Equal(
            "Ya existe un comprador con ese número de documento.",
            problem.Detail);

        PagedResult<BuyerResponse>? buyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        BuyerResponse unchanged = Assert.Single(
            buyers.Items,
            buyer => buyer.Id == secondBuyer.Id);
        Assert.Equal("Grace", unchanged.FirstName);
        Assert.Equal("Hopper", unchanged.LastName);
        Assert.Equal("BUY-UPD-DUP-002", unchanged.DocumentNumber);
        Assert.Equal("grace@example.com", unchanged.Email);
        Assert.Equal("555-0200", unchanged.Phone);
    }

    [Fact]
    public async Task PostBuyer_ReturnsConflict_ForDuplicateActiveDocument_IgnoringCase()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        BuyerResponse firstBuyer = await CreateBuyerAsync(
            client,
            "Ada",
            "Lovelace",
            "BUY-DUP-001",
            "ada@example.com",
            "555-0100");

        // Act
        HttpResponseMessage duplicateResponse = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "  buy-dup-001  ",
                Email = "grace@example.com",
                Phone = "555-0200",
            });
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(
            "application/problem+json",
            duplicateResponse.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem =
            await duplicateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Documento duplicado", problem.Title);
        Assert.Equal(
            "Ya existe un comprador con ese número de documento.",
            problem.Detail);

        PagedResult<BuyerResponse>? buyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        BuyerResponse listed = Assert.Single(buyers.Items);
        Assert.Equal(firstBuyer.Id, listed.Id);
        Assert.Equal("Ada", listed.FirstName);
        Assert.Equal("Lovelace", listed.LastName);
        Assert.Equal("BUY-DUP-001", listed.DocumentNumber);
    }

    [Fact]
    public async Task GetBuyers_TreatsWhitespaceSearchAsFullDirectory()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        _ = await CreateBuyerAsync(client, "Ada", "Lovelace", "BUY-WS-001", null, null);
        _ = await CreateBuyerAsync(client, "Grace", "Hopper", "BUY-WS-002", null, null);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/buyers?search=%20%20%20", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PagedResult<BuyerResponse>? buyers = await response.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        Assert.Equal(2, buyers.Items.Count);
    }

    [Fact]
    public async Task GetBuyers_OrdersByLastNameThenFirstName()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        _ = await CreateBuyerAsync(client, "Zoe", "Lovelace", "BUY-ORDER-001", null, null);
        _ = await CreateBuyerAsync(client, "Grace", "Hopper", "BUY-ORDER-002", null, null);
        _ = await CreateBuyerAsync(client, "Ada", "Lovelace", "BUY-ORDER-003", null, null);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

        // Assert
        PagedResult<BuyerResponse>? buyers = await response.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        Assert.Equal(
            ["BUY-ORDER-002", "BUY-ORDER-003", "BUY-ORDER-001"],
            buyers.Items.Select(buyer => buyer.DocumentNumber));
    }

    [Fact]
    public async Task GetBuyers_FiltersAccentedNames_IgnoringCase()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        _ = await CreateBuyerAsync(client, "Ada", "Muñoz", "BUY-ACCENT-001", null, null);
        _ = await CreateBuyerAsync(client, "Grace", "Hopper", "BUY-ACCENT-002", null, null);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/buyers?search=MU%C3%91OZ", UriKind.Relative));

        // Assert
        PagedResult<BuyerResponse>? buyers = await response.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        BuyerResponse buyer = Assert.Single(buyers.Items);
        Assert.Equal("BUY-ACCENT-001", buyer.DocumentNumber);
    }

    [Fact]
    public async Task GetBuyers_RejectsSearchLongerThan255Characters()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        string allowedSearch = new('a', 255);
        string rejectedSearch = new('a', 256);

        // Act
        HttpResponseMessage allowedResponse = await client.GetAsync(
            new Uri($"/api/buyers?search={allowedSearch}", UriKind.Relative));
        HttpResponseMessage rejectedResponse = await client.GetAsync(
            new Uri($"/api/buyers?search={rejectedSearch}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rejectedResponse.StatusCode);
        ValidationProblemDetails? problem =
            await rejectedResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        Assert.Contains(
            "La búsqueda no debe superar 255 caracteres.",
            problem.Errors["search"]);
    }

    [Fact]
    public async Task BuyersEndpoints_RejectNullBody_WithSpanishValidationProblem()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        using StringContent nullContent = new("null", Encoding.UTF8, "application/json");

        // Act
        HttpResponseMessage postResponse = await client.PostAsync(
            new Uri("/api/buyers", UriKind.Relative),
            nullContent);
        using StringContent putNullContent = new("null", Encoding.UTF8, "application/json");
        HttpResponseMessage putResponse = await client.PutAsync(
            new Uri($"/api/buyers/{Guid.CreateVersion7()}", UriKind.Relative),
            putNullContent);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, postResponse.StatusCode);
        ValidationProblemDetails? postProblem =
            await postResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(postProblem);
        Assert.Contains(
            "El cuerpo de la solicitud es obligatorio.",
            postProblem.Errors["request"]);

        Assert.Equal(HttpStatusCode.BadRequest, putResponse.StatusCode);
        ValidationProblemDetails? putProblem =
            await putResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(putProblem);
        Assert.Contains(
            "El cuerpo de la solicitud es obligatorio.",
            putProblem.Errors["request"]);
    }

    [Fact]
    public async Task GetBuyers_PaginatesDirectoryWithTotalCount()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        await using (AetheriaParkDbContext db = new(_options))
        {
            for (int index = 0; index < 25; index++)
            {
                _ = db.Buyers.Add(new Buyer
                {
                    Id = Guid.CreateVersion7(),
                    FirstName = "Same",
                    LastName = "Paged",
                    DocumentNumber = $"BUY-PAGE-{index:D3}",
                });
            }

            _ = await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage firstResponse = await client.GetAsync(
            new Uri("/api/buyers?page=1&pageSize=10", UriKind.Relative));
        HttpResponseMessage secondResponse = await client.GetAsync(
            new Uri("/api/buyers?page=2&pageSize=10", UriKind.Relative));
        HttpResponseMessage beyondResponse = await client.GetAsync(
            new Uri("/api/buyers?page=999&pageSize=10", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        PagedResult<BuyerResponse>? firstPage =
            await firstResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        PagedResult<BuyerResponse>? secondPage =
            await secondResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(firstPage);
        Assert.NotNull(secondPage);
        Assert.Equal(10, firstPage.Items.Count);
        Assert.Equal(10, secondPage.Items.Count);
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(10, firstPage.PageSize);
        Assert.True(firstPage.TotalCount >= 25);
        Assert.Equal(
            (firstPage.TotalCount + firstPage.PageSize - 1) / firstPage.PageSize,
            firstPage.TotalPages);
        Assert.NotEqual(
            firstPage.Items[0].DocumentNumber,
            secondPage.Items[0].DocumentNumber);
        PagedResult<BuyerResponse>? beyondPage =
            await beyondResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(beyondPage);
        Assert.Empty(beyondPage.Items);
        Assert.Equal(firstPage.TotalCount, beyondPage.TotalCount);
    }

    [Theory]
    [InlineData("page=0&pageSize=10", "page")]
    [InlineData("page=1&pageSize=15", "pageSize")]
    public async Task GetBuyers_RejectsInvalidPagination(string query, string expectedField)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri($"/api/buyers?{query}", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(expectedField, problem.Errors.Keys);
    }

    public static IEnumerable<object[]> InvalidBuyerValues()
    {
        yield return
        [
            nameof(BuyerRequest.FirstName),
            "   ",
            "El nombre es obligatorio.",
        ];
        yield return
        [
            nameof(BuyerRequest.FirstName),
            new string('a', 101),
            "El nombre es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.LastName),
            "   ",
            "El apellido es obligatorio.",
        ];
        yield return
        [
            nameof(BuyerRequest.LastName),
            new string('a', 101),
            "El apellido es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.DocumentNumber),
            "   ",
            "El número de documento es obligatorio.",
        ];
        yield return
        [
            nameof(BuyerRequest.DocumentNumber),
            new string('a', 31),
            "El número de documento es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            $"{new string('a', 250)}@example.com",
            "El correo electrónico es demasiado largo.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            "correo-invalido",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(BuyerRequest.Email),
            "a@b",
            "El correo electrónico no es válido.",
        ];
        yield return
        [
            nameof(BuyerRequest.Phone),
            new string('1', 31),
            "El teléfono es demasiado largo.",
        ];
    }

    [Theory]
    [MemberData(nameof(InvalidBuyerValues))]
    public async Task PostBuyer_ReturnsSpanishValidationProblem_AndDirectoryUnchanged_ForInvalidFields(
        string field,
        string value,
        string expectedMessage)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        BuyerRequestPayload request = CreateInvalidRequest(field, value);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/buyers", request);
        HttpResponseMessage listResponse = await client.GetAsync(
            new Uri("/api/buyers", UriKind.Relative));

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
            error.Key.Equals(field, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(expectedMessage, fieldErrors.Value);

        PagedResult<BuyerResponse>? buyers =
            await listResponse.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        Assert.Empty(buyers.Items);
    }

    public static IEnumerable<object?[]> SearchCases()
    {
        yield return ["ada", "BUY-SEARCH-001"];
        yield return ["LOVELACE", "BUY-SEARCH-001"];
        yield return ["ada lovelace", "BUY-SEARCH-001"];
        yield return ["buy-search-001", "BUY-SEARCH-001"];
        yield return ["ADA.SEARCH@EXAMPLE.COM", "BUY-SEARCH-001"];
        yield return ["555-0100", "BUY-SEARCH-001"];
        yield return ["grace", "BUY-SEARCH-002"];
        yield return ["zzz", null];
        yield return ["%", null];
        yield return ["_", null];
    }

    [Theory]
    [MemberData(nameof(SearchCases))]
    public async Task GetBuyers_FiltersBySearch_IgnoringCase_AcrossNameDocumentEmailAndPhone(
        string search,
        string? expectedDocumentNumber)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        await AuthenticateAsAdminAsync(client);
        _ = await CreateBuyerAsync(
            client,
            "Ada",
            "Lovelace",
            "BUY-SEARCH-001",
            "ada.search@example.com",
            "555-0100");
        _ = await CreateBuyerAsync(
            client,
            "Grace",
            "Hopper",
            "BUY-SEARCH-002",
            "grace.search@example.com",
            "555-0200");

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri(
                $"/api/buyers?search={Uri.EscapeDataString(search)}",
                UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PagedResult<BuyerResponse>? buyers = await response.Content.ReadFromJsonAsync<PagedResult<BuyerResponse>>();
        Assert.NotNull(buyers);
        if (expectedDocumentNumber is null)
        {
            Assert.Empty(buyers.Items);
        }
        else
        {
            BuyerResponse buyer = Assert.Single(buyers.Items);
            Assert.Equal(expectedDocumentNumber, buyer.DocumentNumber);
        }
    }

    private static BuyerRequestPayload CreateInvalidRequest(string field, string value)
    {
        BuyerRequestPayload request = new(
            FirstName: "Ada",
            LastName: "Lovelace",
            DocumentNumber: "BUY-VALID-001",
            Email: "ada@example.com",
            Phone: "555-0100");

        return field switch
        {
            nameof(BuyerRequest.FirstName) => request with { FirstName = value },
            nameof(BuyerRequest.LastName) => request with { LastName = value },
            nameof(BuyerRequest.DocumentNumber) => request with { DocumentNumber = value },
            nameof(BuyerRequest.Email) => request with { Email = value },
            nameof(BuyerRequest.Phone) => request with { Phone = value },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
        };
    }

    private static async Task<BuyerResponse> CreateBuyerAsync(
        HttpClient client,
        string firstName,
        string lastName,
        string documentNumber,
        string? email,
        string? phone)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/buyers",
            new
            {
                FirstName = firstName,
                LastName = lastName,
                DocumentNumber = documentNumber,
                Email = email,
                Phone = phone,
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        BuyerResponse? buyer = await response.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(buyer);
        return buyer;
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

    private sealed record BuyerRequestPayload(
        string FirstName,
        string LastName,
        string DocumentNumber,
        string? Email,
        string? Phone);

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);
}
