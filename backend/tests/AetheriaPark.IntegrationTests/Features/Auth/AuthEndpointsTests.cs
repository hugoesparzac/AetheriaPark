using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.IntegrationTests.Features.Auth;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthEndpointsTests(PostgreSqlFixture fixture) : IAsyncLifetime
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
    public async Task PostLogin_ReturnsTooManyRequests_AfterRepeatedFailures()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        List<HttpStatusCode> statuses = [];
        HttpResponseMessage? lastResponse = null;

        // Act
        for (int attempt = 0; attempt < 6; attempt++)
        {
            using HttpRequestMessage request = CreateLoginRequest(
                "10.0.0.1",
                "wrong-password");
            HttpResponseMessage response = await client.SendAsync(request);
            statuses.Add(response.StatusCode);
            if (attempt == 5)
            {
                lastResponse = response;
            }
            else
            {
                response.Dispose();
            }
        }

        using HttpRequestMessage otherIpRequest = CreateLoginRequest(
            "10.0.0.2",
            "wrong-password");
        using HttpResponseMessage otherIpResponse = await client.SendAsync(otherIpRequest);

        // Assert
        Assert.NotNull(lastResponse);
        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        Assert.Equal(
            "application/problem+json",
            lastResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal("60", lastResponse.Headers.GetValues("Retry-After").Single());
        ProblemDetails? problem = await lastResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Demasiados intentos", problem.Title);
        Assert.Equal(HttpStatusCode.Unauthorized, otherIpResponse.StatusCode);
        lastResponse.Dispose();
    }

    [Fact]
    public async Task PostLogin_PartitionsRateLimitByForwardedClientIp()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        List<HttpStatusCode> statuses = [];

        // Act
        for (int attempt = 0; attempt < 6; attempt++)
        {
            using HttpRequestMessage request = CreateLoginRequest(
                "127.0.0.1",
                "wrong-password",
                "203.0.113.10");
            using HttpResponseMessage response = await client.SendAsync(request);
            statuses.Add(response.StatusCode);
        }

        using HttpRequestMessage otherClientRequest = CreateLoginRequest(
            "127.0.0.1",
            "wrong-password",
            "203.0.113.11");
        using HttpResponseMessage otherClientResponse =
            await client.SendAsync(otherClientRequest);

        // Assert
        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
        Assert.Equal(HttpStatusCode.Unauthorized, otherClientResponse.StatusCode);
    }

    [Fact]
    public async Task PostLogin_ReturnsSpanishValidationProblem_WhenJsonIsMalformed()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        using StringContent content = new("{ not-json", Encoding.UTF8, "application/json");

        // Act
        HttpResponseMessage response = await client.PostAsync(
            new Uri("/api/auth/login", UriKind.Relative),
            content);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        Assert.NotEmpty(problem.Errors);
    }

    [Fact]
    public async Task PostLogin_ReturnsSpanishValidationProblem_WhenBodyIsNull()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        using StringContent content = new("null", Encoding.UTF8, "application/json");

        // Act
        HttpResponseMessage response = await client.PostAsync(
            new Uri("/api/auth/login", UriKind.Relative),
            content);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        Assert.NotEmpty(problem.Errors);
    }

    [Fact]
    public async Task PostLogin_ReturnsSpanishValidationProblem_WhenUsernameIsNull()
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = (string?)null, Password = "ChangeMe123!" });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        Assert.Contains(
            problem.Errors,
            error => error.Key.Equals("Username", StringComparison.OrdinalIgnoreCase)
                && error.Value.Contains("El usuario es obligatorio."));
    }

    [Theory]
    [InlineData("", "ChangeMe123!", "Username")]
    [InlineData("admin", "", "Password")]
    [InlineData(" ", " ", "Username")]
    public async Task PostLogin_ReturnsValidationProblem_WhenCredentialsAreBlank(
        string username,
        string password,
        string expectedField)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Username = username, Password = password });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Datos inválidos", problem.Title);
        KeyValuePair<string, string[]> fieldErrors = problem.Errors.Single(error =>
            error.Key.Equals(expectedField, StringComparison.OrdinalIgnoreCase));
        Assert.NotEmpty(fieldErrors.Value);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("malformed")]
    public async Task ProtectedProfile_ReturnsUnauthorized_ForExpiredOrMalformedToken(string tokenKind)
    {
        // Arrange
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        string token = tokenKind == "expired" ? CreateExpiredToken() : "not-a-jwt";
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            new Uri("/api/auth/me", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("No autorizado", problem.Title);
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
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("No autorizado", problem.Title);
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

    [Fact]
    public async Task ProtectedEndpoints_ReturnForbiddenProblemDetails_WhenRequiredRoleIsMissing()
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
            new Uri("/api/sales", UriKind.Relative));

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Acceso denegado", problem.Title);
        Assert.Equal((int)HttpStatusCode.Forbidden, problem.Status);
    }

    private static HttpRequestMessage CreateLoginRequest(
        string ipAddress,
        string password,
        string? forwardedFor = null)
    {
        HttpRequestMessage request = new(
            HttpMethod.Post,
            new Uri("/api/auth/login", UriKind.Relative))
        {
            Content = JsonContent.Create(new { Username = "admin", Password = password }),
        };
        _ = request.Headers.TryAddWithoutValidation("X-Test-Remote-IP", ipAddress);
        if (forwardedFor is not null)
        {
            _ = request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        }

        return request;
    }

    private static string CreateExpiredToken()
    {
        SymmetricSecurityKey signingKey = new(
            Encoding.UTF8.GetBytes(AetheriaParkWebApplicationFactory.SigningKey));
        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = "AetheriaPark",
            Audience = "AetheriaParkPortal",
            Expires = DateTime.UtcNow.AddMinutes(-5),
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", Guid.NewGuid().ToString()),
                new Claim("name", "Ada Lovelace"),
                new Claim("role", "Admin"),
            ]),
            SigningCredentials = new SigningCredentials(
                signingKey,
                SecurityAlgorithms.HmacSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private sealed record LoginResponse(string Token, string EmployeeName, string Role);

    private sealed record CurrentUserResponse(string EmployeeName, string Role);
}
