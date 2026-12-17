using System.Globalization;
using System.Net;
using System.Text.Json;
using AetheriaPark.Data.Persistence;
using AetheriaPark.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.IntegrationTests.Common;

[Collection(PostgreSqlCollection.Name)]
public sealed class OpenApiDocumentTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string OpenApiPath = "/openapi/v1.json";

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
    public async Task GetOpenApiDocument_PublishesVersionAndBearerSecurity()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();

        // Act
        JsonElement root = document.RootElement;
        JsonElement components = GetRequiredProperty(root, "components");
        JsonElement securitySchemes = GetRequiredProperty(components, "securitySchemes");
        JsonElement bearer = GetRequiredProperty(securitySchemes, "Bearer");
        JsonElement globalSecurity = GetRequiredProperty(root, "security");
        JsonElement login = GetOperation(root, "/api/auth/login", "post");
        JsonElement me = GetOperation(root, "/api/auth/me", "get");

        // Assert
        Assert.Equal("3.1.1", GetRequiredProperty(root, "openapi").GetString());
        Assert.Equal("http", GetRequiredProperty(bearer, "type").GetString());
        Assert.Equal("bearer", GetRequiredProperty(bearer, "scheme").GetString());
        Assert.Equal("JWT", GetRequiredProperty(bearer, "bearerFormat").GetString());
        Assert.Contains(
            globalSecurity.EnumerateArray(),
            requirement => requirement.TryGetProperty("Bearer", out _));
        Assert.True(IsAnonymous(login));
        Assert.False(IsAnonymous(me));
    }

    [Fact]
    public async Task AllRequestBodies_AreRequiredAndUseApplicationJson()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;
        int requestBodyCount = 0;

        // Act
        foreach ((string path, string method, JsonElement operation) in EnumerateOperations(root))
        {
            if (!operation.TryGetProperty("requestBody", out JsonElement requestBody))
            {
                continue;
            }

            requestBodyCount++;
            JsonElement content = GetRequiredProperty(requestBody, "content");
            JsonElement mediaType = GetRequiredProperty(content, "application/json");
            JsonElement schema = GetRequiredProperty(mediaType, "schema");
            HashSet<string> contentTypes = GetContentTypes(content);

            // Assert
            Assert.True(
                GetRequiredProperty(requestBody, "required").GetBoolean(),
                $"{method} {path} must document a required request body.");
            Assert.Equal("application/json", Assert.Single(contentTypes));
            Assert.False(
                schema.TryGetProperty("oneOf", out _),
                $"{method} {path} must not document a nullable request body schema.");
            Assert.False(
                AllowsNull(schema),
                $"{method} {path} must not document a nullable request body schema.");
        }

        Assert.True(requestBodyCount > 0, "The document must contain request bodies.");
        Assert.Equal(16, requestBodyCount);
    }

    [Fact]
    public async Task AllResponses_UseCanonicalContentTypes()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;

        // Act
        foreach ((string path, string method, JsonElement operation) in EnumerateOperations(root))
        {
            JsonElement responses = GetRequiredProperty(operation, "responses");
            foreach (JsonProperty responseProperty in responses.EnumerateObject())
            {
                if (!int.TryParse(
                        responseProperty.Name,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out int statusCode))
                {
                    continue;
                }

                JsonElement response = responseProperty.Value;
                bool hasContent = response.TryGetProperty("content", out JsonElement content)
                    && content.ValueKind == JsonValueKind.Object
                    && content.EnumerateObject().Any();

                if (statusCode is 204 or 205 or 304)
                {
                    // Assert
                    Assert.False(
                        hasContent,
                        $"{method} {path} {statusCode} must not document response content.");
                    continue;
                }

                // Assert
                Assert.True(
                    hasContent,
                    $"{method} {path} {statusCode} must document a response body.");
                string expectedContentType = statusCode is >= 200 and < 300
                    ? "application/json"
                    : "application/problem+json";
                HashSet<string> contentTypes = GetContentTypes(content);
                Assert.Equal(expectedContentType, Assert.Single(contentTypes));
            }
        }

        // Assert
        Assert.False(ContainsString(root, "text/plain"));
        Assert.False(ContainsString(root, "text/json"));
    }

    [Fact]
    public async Task SecuredOperations_DocumentAuthenticationRolesAndForbiddenResponses()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;
        JsonElement login = GetOperation(root, "/api/auth/login", "post");
        JsonElement loginRoles = GetRequiredProperty(login, "x-roles");

        // Act
        string loginRole = Assert.Single(
            loginRoles.EnumerateArray().Select(role => role.GetString() ?? string.Empty));

        // Assert
        Assert.True(IsAnonymous(login));
        Assert.Equal("Anonymous", loginRole);
        Assert.False(HasResponse(login, "403"));

        foreach ((string path, string method, JsonElement operation) in EnumerateOperations(root))
        {
            if (IsAnonymous(operation))
            {
                continue;
            }

            Assert.True(
                HasResponse(operation, "401"),
                $"{method} {path} must document a 401 response.");

            JsonElement roles = GetRequiredProperty(operation, "x-roles");
            string[] roleValues = roles.EnumerateArray()
                .Select(role => role.GetString() ?? string.Empty)
                .ToArray();
            Assert.NotEmpty(roleValues);
            Assert.All(
                roleValues,
                role => Assert.True(
                    role is "Anonymous" or "Authenticated" or "Admin" or "RideOperator",
                    $"Unexpected role '{role}' on {method} {path}."));

            bool hasRestrictedRole = roleValues.Length == 1
                && roleValues[0] is "Admin" or "RideOperator";
            if (hasRestrictedRole)
            {
                Assert.True(
                    HasResponse(operation, "403"),
                    $"{method} {path} must document a 403 response.");
            }
        }
    }

    [Fact]
    public async Task OperationsAndTags_AreDescribed()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;
        JsonElement info = GetRequiredProperty(root, "info");
        List<string> operationIds = [];

        // Act
        string title = GetRequiredProperty(info, "title").GetString() ?? string.Empty;
        string description = GetRequiredProperty(info, "description").GetString() ?? string.Empty;
        string version = GetRequiredProperty(info, "version").GetString() ?? string.Empty;

        // Assert
        Assert.Equal("AetheriaPark API", title);
        Assert.False(string.IsNullOrWhiteSpace(description));
        Assert.False(string.IsNullOrWhiteSpace(version));

        foreach ((string path, string method, JsonElement operation) in EnumerateOperations(root))
        {
            string summary = GetRequiredProperty(operation, "summary").GetString() ?? string.Empty;
            string operationId = GetRequiredProperty(operation, "operationId").GetString()
                ?? string.Empty;
            Assert.False(
                string.IsNullOrWhiteSpace(summary),
                $"{method} {path} must have a summary.");
            Assert.False(
                string.IsNullOrWhiteSpace(operationId),
                $"{method} {path} must have an operationId.");
            operationIds.Add(operationId);
        }

        Assert.Equal(
            operationIds.Count,
            operationIds.ToHashSet(StringComparer.Ordinal).Count);

        JsonElement tags = GetRequiredProperty(root, "tags");
        string[] expectedTags =
        [
            "Auth",
            "Users",
            "Employees",
            "Rides",
            "Schedules",
            "Buyers",
            "Sales",
            "Tickets",
            "Reports",
        ];
        string[] actualTags = tags.EnumerateArray()
            .Select(tag => GetRequiredProperty(tag, "name").GetString() ?? string.Empty)
            .ToArray();
        Assert.Equal(expectedTags, actualTags);
        Assert.All(
            tags.EnumerateArray(),
            tag => Assert.False(
                string.IsNullOrWhiteSpace(
                    GetRequiredProperty(tag, "description").GetString()),
                $"Tag '{GetRequiredProperty(tag, "name").GetString()}' must have a description."));
    }

    [Fact]
    public async Task Login_DocumentsRateLimitResponse()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;
        JsonElement login = GetOperation(root, "/api/auth/login", "post");
        JsonElement responses = GetRequiredProperty(login, "responses");

        // Act
        JsonElement rateLimited = GetRequiredProperty(responses, "429");
        JsonElement headers = GetRequiredProperty(rateLimited, "headers");
        JsonElement retryAfter = GetRequiredProperty(headers, "Retry-After");

        // Assert
        Assert.False(
            string.IsNullOrWhiteSpace(GetRequiredProperty(rateLimited, "description").GetString()));
        Assert.False(
            string.IsNullOrWhiteSpace(GetRequiredProperty(retryAfter, "description").GetString()));
    }

    [Fact]
    public async Task SalesBadRequests_DocumentValidationProblemDetails()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;
        (string Path, string Method)[] endpoints =
        [
            ("/api/sales", "post"),
            ("/api/sales/{saleId}/tickets/{ticketId}/reschedule", "post"),
            ("/api/sales/rides/{rideId}/slots", "get"),
        ];

        // Act
        foreach ((string path, string method) in endpoints)
        {
            JsonElement responses = GetRequiredProperty(
                GetOperation(root, path, method),
                "responses");
            JsonElement badRequest = GetRequiredProperty(responses, "400");
            JsonElement content = GetRequiredProperty(badRequest, "content");
            JsonElement problemDetails = GetRequiredProperty(content, "application/problem+json");
            JsonElement schema = GetRequiredProperty(problemDetails, "schema");
            string reference = GetRequiredProperty(schema, "$ref").GetString()
                ?? string.Empty;

            // Assert
            Assert.Contains("ValidationProblemDetails", reference, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task QueryParameters_DocumentConstraints()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;
        JsonElement buyers = GetOperation(root, "/api/buyers", "get");
        JsonElement dailyTickets = GetOperation(root, "/api/reports/daily-tickets", "get");
        JsonElement monthlyRevenue = GetOperation(root, "/api/reports/monthly-revenue", "get");
        JsonElement slots = GetOperation(root, "/api/sales/rides/{rideId}/slots", "get");
        JsonElement ticketCheckIn = GetSchema(root, "TicketCheckInRequest");

        // Act
        JsonElement page = GetParameter(buyers, "page");
        JsonElement pageSize = GetParameter(buyers, "pageSize");
        JsonElement search = GetParameter(buyers, "search");
        JsonElement reportDate = GetParameter(dailyTickets, "date");
        JsonElement reportRideId = GetParameter(dailyTickets, "rideId");
        JsonElement month = GetParameter(monthlyRevenue, "month");
        JsonElement year = GetParameter(monthlyRevenue, "year");
        JsonElement slotDate = GetParameter(slots, "date");
        JsonElement ticketCode = GetSchemaProperty(ticketCheckIn, "ticketCode");

        // Assert
        Assert.Equal(
            1,
            GetRequiredProperty(GetRequiredProperty(page, "schema"), "minimum").GetInt32());
        int[] expectedPageSizes = [10, 30, 100];
        int[] actualPageSizes = GetRequiredProperty(
                GetRequiredProperty(pageSize, "schema"),
                "enum")
            .EnumerateArray()
            .Select(value => value.GetInt32())
            .ToArray();
        Assert.Equal(expectedPageSizes, actualPageSizes);
        Assert.Equal(
            255,
            GetRequiredProperty(GetRequiredProperty(search, "schema"), "maxLength").GetInt32());

        Assert.True(GetRequiredProperty(reportDate, "required").GetBoolean());
        Assert.Equal(
            "date",
            GetRequiredProperty(GetRequiredProperty(reportDate, "schema"), "format").GetString());
        Assert.Equal(
            "uuid",
            GetRequiredProperty(GetRequiredProperty(reportRideId, "schema"), "format").GetString());

        Assert.True(GetRequiredProperty(month, "required").GetBoolean());
        JsonElement monthSchema = GetRequiredProperty(month, "schema");
        Assert.True(TypeContains(monthSchema, "integer"));
        Assert.Equal(1, GetRequiredProperty(monthSchema, "minimum").GetInt32());
        Assert.Equal(12, GetRequiredProperty(monthSchema, "maximum").GetInt32());
        Assert.True(GetRequiredProperty(year, "required").GetBoolean());
        JsonElement yearSchema = GetRequiredProperty(year, "schema");
        Assert.True(TypeContains(yearSchema, "integer"));
        Assert.Equal(2000, GetRequiredProperty(yearSchema, "minimum").GetInt32());
        Assert.Equal(2100, GetRequiredProperty(yearSchema, "maximum").GetInt32());

        Assert.True(GetRequiredProperty(slotDate, "required").GetBoolean());
        Assert.Equal(
            "date",
            GetRequiredProperty(GetRequiredProperty(slotDate, "schema"), "format").GetString());

        Assert.Equal(32, GetRequiredProperty(ticketCode, "maxLength").GetInt32());
    }

    [Fact]
    public async Task Schemas_DocumentRequirednessEnumsAndExamples()
    {
        // Arrange
        using JsonDocument document = await GetOpenApiDocumentAsync();
        JsonElement root = document.RootElement;

        // Act
        HashSet<string> buyerRequired =
            GetRequiredProperties(GetSchema(root, "BuyerRequest"));
        HashSet<string> rideRequired =
            GetRequiredProperties(GetSchema(root, "RideRequest"));
        HashSet<string> employeeRequired =
            GetRequiredProperties(GetSchema(root, "EmployeeRequest"));
        HashSet<string> scheduleRequired =
            GetRequiredProperties(GetSchema(root, "RideScheduleRequest"));
        HashSet<string> userUpdateRequired =
            GetRequiredProperties(GetSchema(root, "UserUpdateRequest"));
        JsonElement userCreate = GetSchema(root, "UserCreateRequest");
        JsonElement userUpdate = GetSchema(root, "UserUpdateRequest");
        JsonElement userStatus = GetSchema(root, "UserStatusRequest");
        JsonElement reschedule = GetSchema(root, "SaleTicketRescheduleRequest");
        HashSet<string> roleValues = GetEnumValues(
            GetSchemaProperty(GetSchema(root, "EmployeeRequest"), "role"));
        HashSet<string> statusValues = GetEnumValues(
            GetSchemaProperty(GetSchema(root, "ReportRideOptionResponse"), "status"));
        HashSet<string> operatorRideStatusValues = GetEnumValues(
            GetSchemaProperty(GetSchema(root, "OperatorAssignedRideResponse"), "status"));
        HashSet<string> topBuyerStatusValues = GetEnumValues(
            GetSchemaProperty(GetSchema(root, "TopBuyerResponse"), "status"));
        HashSet<string> pagedRequired =
            GetRequiredProperties(GetSchema(root, "PagedResultOfBuyerResponse"));
        JsonElement loginToken = GetSchemaProperty(GetSchema(root, "LoginResponse"), "token");
        JsonElement ticketCheckIn = GetSchema(root, "TicketCheckInRequest");
        JsonElement signInExample = GetSchemaExample(GetSchema(root, "SignInRequest"));
        JsonElement loginExample = GetSchemaExample(GetSchema(root, "LoginResponse"));

        // Assert
        Assert.DoesNotContain("email", buyerRequired);
        Assert.DoesNotContain("phone", buyerRequired);
        Assert.DoesNotContain("description", rideRequired);
        Assert.DoesNotContain("phone", employeeRequired);
        Assert.DoesNotContain("dayOfWeek", scheduleRequired);
        Assert.DoesNotContain("password", userUpdateRequired);

        Assert.False(AllowsNull(GetSchemaProperty(userCreate, "isActive")));
        Assert.Contains("isActive", GetRequiredProperties(userCreate));
        Assert.False(AllowsNull(GetSchemaProperty(userUpdate, "isActive")));
        Assert.Contains("isActive", GetRequiredProperties(userUpdate));
        Assert.False(AllowsNull(GetSchemaProperty(userStatus, "isActive")));
        Assert.Contains("isActive", GetRequiredProperties(userStatus));
        Assert.False(AllowsNull(GetSchemaProperty(reschedule, "usageTime")));
        Assert.Contains("usageTime", GetRequiredProperties(reschedule));

        Assert.Contains("Admin", roleValues);
        Assert.Contains("RideOperator", roleValues);
        Assert.Contains("Active", statusValues);
        Assert.Contains("Inactive", statusValues);
        Assert.Contains("Removed", statusValues);
        Assert.Equal(2, operatorRideStatusValues.Count);
        Assert.Contains("Active", operatorRideStatusValues);
        Assert.Contains("Inactive", operatorRideStatusValues);
        Assert.DoesNotContain("Removed", operatorRideStatusValues);
        Assert.Equal(2, topBuyerStatusValues.Count);
        Assert.Contains("Active", topBuyerStatusValues);
        Assert.Contains("Removed", topBuyerStatusValues);
        Assert.DoesNotContain("Inactive", topBuyerStatusValues);
        Assert.Contains("totalPages", pagedRequired);
        Assert.False(
            string.IsNullOrWhiteSpace(GetRequiredProperty(loginToken, "description").GetString()));
        Assert.Equal(
            32,
            GetRequiredProperty(
                GetSchemaProperty(ticketCheckIn, "ticketCode"),
                "maxLength").GetInt32());
        Assert.False(
            string.IsNullOrWhiteSpace(
                GetRequiredProperty(signInExample, "username").GetString()));
        Assert.False(
            string.IsNullOrWhiteSpace(
                GetRequiredProperty(signInExample, "password").GetString()));
        Assert.False(
            string.IsNullOrWhiteSpace(GetRequiredProperty(loginExample, "token").GetString()));
    }

    private async Task<JsonDocument> GetOpenApiDocumentAsync()
    {
        await using AetheriaParkWebApplicationFactory factory = new(fixture);
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(
            new Uri(OpenApiPath, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(json);
    }

    private static IEnumerable<(string Path, string Method, JsonElement Operation)>
        EnumerateOperations(JsonElement root)
    {
        JsonElement paths = GetRequiredProperty(root, "paths");
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            if (path.Name.StartsWith("/api/test/", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (method.Name is "get" or "post" or "put" or "patch" or "delete")
                {
                    yield return (path.Name, method.Name.ToUpperInvariant(), method.Value);
                }
            }
        }
    }

    private static JsonElement GetOperation(JsonElement root, string path, string method)
    {
        JsonElement paths = GetRequiredProperty(root, "paths");
        JsonElement pathItem = GetRequiredProperty(paths, path);
        return GetRequiredProperty(pathItem, method);
    }

    private static JsonElement GetParameter(JsonElement operation, string name)
    {
        JsonElement parameters = GetRequiredProperty(operation, "parameters");
        foreach (JsonElement parameter in parameters.EnumerateArray())
        {
            if (string.Equals(
                    GetRequiredProperty(parameter, "name").GetString(),
                    name,
                    StringComparison.Ordinal))
            {
                return parameter;
            }
        }

        Assert.Fail($"Missing parameter '{name}'.");
        return default;
    }

    private static JsonElement GetSchema(JsonElement root, string schemaName)
    {
        JsonElement components = GetRequiredProperty(root, "components");
        JsonElement schemas = GetRequiredProperty(components, "schemas");
        return GetRequiredProperty(schemas, schemaName);
    }

    private static JsonElement GetSchemaProperty(JsonElement schema, string propertyName)
    {
        JsonElement properties = GetRequiredProperty(schema, "properties");
        return GetRequiredProperty(properties, propertyName);
    }

    private static JsonElement GetSchemaExample(JsonElement schema)
    {
        JsonElement examples = GetRequiredProperty(schema, "examples");
        Assert.True(examples.GetArrayLength() > 0, "Schema must include at least one example.");
        return examples[0];
    }

    private static JsonElement GetRequiredProperty(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value))
        {
            Assert.Fail($"Missing property '{propertyName}'.");
        }

        return value;
    }

    private static HashSet<string> GetRequiredProperties(JsonElement schema)
    {
        if (!schema.TryGetProperty("required", out JsonElement required))
        {
            return [];
        }

        return required.EnumerateArray()
            .Select(property => property.GetString() ?? string.Empty)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> GetEnumValues(JsonElement schema)
    {
        if (!schema.TryGetProperty("enum", out JsonElement values))
        {
            return [];
        }

        return values.EnumerateArray()
            .Select(value => value.GetString() ?? string.Empty)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> GetContentTypes(JsonElement content) =>
        content.EnumerateObject()
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

    private static bool AllowsNull(JsonElement schema)
    {
        if (!schema.TryGetProperty("type", out JsonElement type))
        {
            return false;
        }

        if (type.ValueKind == JsonValueKind.String)
        {
            return string.Equals(type.GetString(), "null", StringComparison.Ordinal);
        }

        return type.ValueKind == JsonValueKind.Array
            && type.EnumerateArray()
                .Any(item => string.Equals(item.GetString(), "null", StringComparison.Ordinal));
    }

    private static bool TypeContains(JsonElement schema, string expectedType)
    {
        if (!schema.TryGetProperty("type", out JsonElement type))
        {
            return false;
        }

        if (type.ValueKind == JsonValueKind.String)
        {
            return string.Equals(type.GetString(), expectedType, StringComparison.Ordinal);
        }

        return type.ValueKind == JsonValueKind.Array
            && type.EnumerateArray()
                .Any(item => string.Equals(item.GetString(), expectedType, StringComparison.Ordinal));
    }

    private static bool IsAnonymous(JsonElement operation) =>
        operation.TryGetProperty("security", out JsonElement security)
        && security.ValueKind == JsonValueKind.Array
        && security.GetArrayLength() == 0;

    private static bool HasResponse(JsonElement operation, string statusCode) =>
        operation.TryGetProperty("responses", out JsonElement responses)
        && responses.TryGetProperty(statusCode, out _);

    private static bool ContainsString(JsonElement element, string value)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return string.Equals(element.GetString(), value, StringComparison.Ordinal);
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            return element.EnumerateObject()
                .Any(property => ContainsString(property.Value, value));
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray()
                .Any(item => ContainsString(item, value));
        }

        return false;
    }
}
