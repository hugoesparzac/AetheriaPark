using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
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

namespace AetheriaPark.IntegrationTests.Features.Sales;

[Collection(PostgreSqlCollection.Name)]
public sealed class SalesBuyerEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task SalesBuyerSearch_FindsActiveBuyersByNameDocumentEmailPhone()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer ada = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Ada",
            LastName = "Lovelace",
            DocumentNumber = "DOC-ADA-001",
            Email = "ada@example.com",
            Phone = "555-1111",
        };
        Buyer grace = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Grace",
            LastName = "Hopper",
            DocumentNumber = "DOC-GRACE-001",
            Email = "grace@example.com",
            Phone = "555-2222",
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(ada);
            _ = db.Buyers.Add(grace);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage byNameResponse = await client.GetAsync(
            new Uri("/api/sales/buyers?search=Ada", UriKind.Relative));
        HttpResponseMessage byDocumentResponse = await client.GetAsync(
            new Uri("/api/sales/buyers?search=DOC-GRACE-001", UriKind.Relative));
        HttpResponseMessage byEmailResponse = await client.GetAsync(
            new Uri(
                $"/api/sales/buyers?search={Uri.EscapeDataString("ada@example.com")}",
                UriKind.Relative));
        HttpResponseMessage byPhoneResponse = await client.GetAsync(
            new Uri("/api/sales/buyers?search=555-2222", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, byNameResponse.StatusCode);
        List<BuyerResponse>? byName =
            await byNameResponse.Content.ReadFromJsonAsync<List<BuyerResponse>>();
        Assert.NotNull(byName);
        BuyerResponse nameMatch = Assert.Single(byName);
        Assert.Equal(ada.Id, nameMatch.Id);

        Assert.Equal(HttpStatusCode.OK, byDocumentResponse.StatusCode);
        List<BuyerResponse>? byDocument =
            await byDocumentResponse.Content.ReadFromJsonAsync<List<BuyerResponse>>();
        Assert.NotNull(byDocument);
        BuyerResponse documentMatch = Assert.Single(byDocument);
        Assert.Equal(grace.Id, documentMatch.Id);

        Assert.Equal(HttpStatusCode.OK, byEmailResponse.StatusCode);
        List<BuyerResponse>? byEmail =
            await byEmailResponse.Content.ReadFromJsonAsync<List<BuyerResponse>>();
        Assert.NotNull(byEmail);
        BuyerResponse emailMatch = Assert.Single(byEmail);
        Assert.Equal(ada.Id, emailMatch.Id);

        Assert.Equal(HttpStatusCode.OK, byPhoneResponse.StatusCode);
        List<BuyerResponse>? byPhone =
            await byPhoneResponse.Content.ReadFromJsonAsync<List<BuyerResponse>>();
        Assert.NotNull(byPhone);
        BuyerResponse phoneMatch = Assert.Single(byPhone);
        Assert.Equal(grace.Id, phoneMatch.Id);
    }

    [Fact]
    public async Task SalesBuyerSearch_ExcludesRemovedBuyers()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        Buyer activeBuyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Active",
            LastName = "Buyer",
            DocumentNumber = "DOC-ACTIVE-001",
            Email = "active@example.com",
        };
        Buyer removedBuyer = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = "Removed",
            LastName = "Buyer",
            DocumentNumber = "DOC-REMOVED-001",
            Email = "removed@example.com",
            DeletedAt = DateTimeOffset.UtcNow,
        };
        await using (AetheriaParkDbContext db = new(_options))
        {
            _ = db.Buyers.Add(activeBuyer);
            _ = db.Buyers.Add(removedBuyer);
            _ = await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage sharedTermResponse = await client.GetAsync(
            new Uri("/api/sales/buyers?search=Buyer", UriKind.Relative));
        HttpResponseMessage removedDocumentResponse = await client.GetAsync(
            new Uri("/api/sales/buyers?search=DOC-REMOVED-001", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.OK, sharedTermResponse.StatusCode);
        List<BuyerResponse>? sharedTermResults =
            await sharedTermResponse.Content.ReadFromJsonAsync<List<BuyerResponse>>();
        Assert.NotNull(sharedTermResults);
        BuyerResponse match = Assert.Single(sharedTermResults);
        Assert.Equal(activeBuyer.Id, match.Id);

        Assert.Equal(HttpStatusCode.OK, removedDocumentResponse.StatusCode);
        List<BuyerResponse>? removedDocumentResults =
            await removedDocumentResponse.Content.ReadFromJsonAsync<List<BuyerResponse>>();
        Assert.NotNull(removedDocumentResults);
        Assert.Empty(removedDocumentResults);
    }

    [Fact]
    public async Task SalesBuyerQuickRegister_TrimsNormalizesAndAllowsSharedEmail()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));

        // Act
        HttpResponseMessage firstResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = "  Ada  ",
                LastName = "  Lovelace  ",
                DocumentNumber = "  DOC-QUICK-001  ",
                Email = "  FAMILY@EXAMPLE.COM  ",
                Phone = "  555-0100  ",
            });
        HttpResponseMessage secondResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "DOC-QUICK-002",
                Email = "family@example.com",
                Phone = (string?)null,
            });

        // Assert
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Null(firstResponse.Headers.Location);
        BuyerResponse? first =
            await firstResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(first);
        Assert.Equal("Ada", first.FirstName);
        Assert.Equal("Lovelace", first.LastName);
        Assert.Equal("DOC-QUICK-001", first.DocumentNumber);
        Assert.Equal("family@example.com", first.Email);
        Assert.Equal("555-0100", first.Phone);

        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        BuyerResponse? second =
            await secondResponse.Content.ReadFromJsonAsync<BuyerResponse>();
        Assert.NotNull(second);
        Assert.Equal("family@example.com", second.Email);

        await using AetheriaParkDbContext db = new(_options);
        Buyer? storedFirst = await db.Buyers.SingleOrDefaultAsync(
            buyer => buyer.Id == first.Id);
        Assert.NotNull(storedFirst);
        Assert.Equal("Ada", storedFirst.FirstName);
        Assert.Equal("DOC-QUICK-001", storedFirst.DocumentNumber);
        Assert.Equal("family@example.com", storedFirst.Email);
        Assert.Equal("555-0100", storedFirst.Phone);
    }

    [Fact]
    public async Task SalesBuyerQuickRegister_RejectsBlankLongMalformedAndDuplicateDocument()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        (Guid userId, Guid employeeId) = await CreateRideOperatorUserAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTokenForRole("RideOperator", userId, employeeId));
        HttpResponseMessage existingResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "DOC-DUP-001",
                Email = "ada@example.com",
                Phone = (string?)null,
            });
        Assert.Equal(HttpStatusCode.Created, existingResponse.StatusCode);

        // Act
        HttpResponseMessage blankResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = "   ",
                LastName = "Lovelace",
                DocumentNumber = "DOC-BLANK-001",
                Email = (string?)null,
                Phone = (string?)null,
            });
        HttpResponseMessage longResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = new string('a', 101),
                LastName = "Lovelace",
                DocumentNumber = "DOC-LONG-001",
                Email = (string?)null,
                Phone = (string?)null,
            });
        HttpResponseMessage malformedEmailResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = "Ada",
                LastName = "Lovelace",
                DocumentNumber = "DOC-EMAIL-001",
                Email = "correo-invalido",
                Phone = (string?)null,
            });
        HttpResponseMessage duplicateDocumentResponse = await client.PostAsJsonAsync(
            "/api/sales/buyers",
            new
            {
                FirstName = "Grace",
                LastName = "Hopper",
                DocumentNumber = "  doc-dup-001  ",
                Email = (string?)null,
                Phone = (string?)null,
            });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, blankResponse.StatusCode);
        ValidationProblemDetails? blankProblem =
            await blankResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(blankProblem);
        Assert.Equal("Datos inválidos", blankProblem.Title);
        KeyValuePair<string, string[]> blankNameErrors = blankProblem.Errors.Single(error =>
            error.Key.Equals(nameof(BuyerRequest.FirstName), StringComparison.OrdinalIgnoreCase));
        Assert.Contains("El nombre es obligatorio.", blankNameErrors.Value);

        Assert.Equal(HttpStatusCode.BadRequest, longResponse.StatusCode);
        ValidationProblemDetails? longProblem =
            await longResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(longProblem);
        KeyValuePair<string, string[]> longNameErrors = longProblem.Errors.Single(error =>
            error.Key.Equals(nameof(BuyerRequest.FirstName), StringComparison.OrdinalIgnoreCase));
        Assert.Contains("El nombre es demasiado largo.", longNameErrors.Value);

        Assert.Equal(HttpStatusCode.BadRequest, malformedEmailResponse.StatusCode);
        ValidationProblemDetails? emailProblem =
            await malformedEmailResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(emailProblem);
        KeyValuePair<string, string[]> emailErrors = emailProblem.Errors.Single(error =>
            error.Key.Equals(nameof(BuyerRequest.Email), StringComparison.OrdinalIgnoreCase));
        Assert.Contains("El correo electrónico no es válido.", emailErrors.Value);

        Assert.Equal(HttpStatusCode.Conflict, duplicateDocumentResponse.StatusCode);
        ProblemDetails? duplicateProblem =
            await duplicateDocumentResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(duplicateProblem);
        Assert.Equal("Documento duplicado", duplicateProblem.Title);
        Assert.Equal(
            "Ya existe un comprador con ese número de documento.",
            duplicateProblem.Detail);

        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(1, await db.Buyers.CountAsync());
    }

    [Theory]
    [InlineData("GET", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "Admin", HttpStatusCode.Forbidden)]
    [InlineData("POST", null, HttpStatusCode.Unauthorized)]
    [InlineData("POST", "Admin", HttpStatusCode.Forbidden)]
    public async Task SalesBuyerEndpoints_DenyAdminAndAnonymous(
        string method,
        string? role,
        HttpStatusCode expectedStatus)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        if (role is not null)
        {
            await AuthenticateAsAdminAsync(client);
        }

        using HttpRequestMessage request = method == "GET"
            ? new HttpRequestMessage(
                HttpMethod.Get,
                "/api/sales/buyers?search=Ada")
            : new HttpRequestMessage(HttpMethod.Post, "/api/sales/buyers")
            {
                Content = JsonContent.Create(new
                {
                    FirstName = "Ada",
                    LastName = "Lovelace",
                    DocumentNumber = "DOC-DENIED-001",
                    Email = (string?)null,
                    Phone = (string?)null,
                }),
            };

        // Act
        HttpResponseMessage response = await client.SendAsync(request);

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
        await using AetheriaParkDbContext db = new(_options);
        Assert.Equal(0, await db.Buyers.CountAsync());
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

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);
}
