using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AetheriaPark.API.Features.Auth;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Business.Features.Rides;
using AetheriaPark.Business.Features.Sales;
using AetheriaPark.Business.Features.Tickets;
using AetheriaPark.Business.Features.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

namespace AetheriaPark.API.Common.OpenApi;

internal static class AetheriaParkOpenApi
{
    private static readonly string[] _tagOrder =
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

    private static readonly Lazy<XDocument?> _xmlDocumentation =
        new(LoadXmlDocumentation);

    public static void Configure(OpenApiOptions options)
    {
        _ = options.AddDocumentTransformer(ConfigureDocument);
        _ = options.AddOperationTransformer(TransformOperation);
        _ = options.AddSchemaTransformer(TransformSchema);
    }

    private static Task ConfigureDocument(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info ??= new OpenApiInfo();
        document.Info.Title = "AetheriaPark API";
        document.Info.Version = "1.0.0";
        document.Info.Summary = "Internal amusement park management API.";
        document.Info.Description =
            """
            Internal **AetheriaPark** management API for a single amusement park.

            ## Authentication
            Call `POST /api/auth/login` to obtain a JWT, then send it as
            `Authorization: Bearer <token>`. The login endpoint is limited to
            5 requests per minute per client IP.

            ## Roles
            - `Admin`: full access to the ride catalog, staff, login accounts,
              buyers, and reports.
            - `RideOperator`: access only to assigned rides, schedules, sales,
              and visitor check-in.

            ## Conventions
            - Success responses use `application/json`; errors use
              `application/problem+json`.
            - Paged endpoints return `items`, `page`, `pageSize`, `totalCount`,
              and `totalPages`.
            - Dates and times use the configured park time zone.
            - See [API conventions](https://github.com/hugoesparzac/AetheriaPark/blob/develop/docs/api_conventions.md)
              and [domain assumptions](https://github.com/hugoesparzac/AetheriaPark/blob/develop/docs/assumptions.md)
              for business rules.
            """;
        document.Tags = CreateTags();

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "JWT Bearer token issued by /api/auth/login.",
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document, null)] = [],
        });

        return Task.CompletedTask;
    }

    private static SortedSet<OpenApiTag> CreateTags()
    {
        SortedSet<OpenApiTag> tags = new(Comparer<OpenApiTag>.Create(CompareTags));
        _ = tags.Add(new OpenApiTag
        {
            Name = "Auth",
            Description = "Login, token issuance, and current profile.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Users",
            Description = "Admin-managed login accounts.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Employees",
            Description = "Staff directory and ride assignments.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Rides",
            Description = "Ride catalog and operator-assigned ride details.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Schedules",
            Description = "Fixed-duration operating schedules and slot capacity.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Buyers",
            Description = "Buyer directory and sale-time buyer search.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Sales",
            Description = "Ticket sales, history, rescheduling, cancellation, and vouchers.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Tickets",
            Description = "Visitor check-in by ticket code.",
        });
        _ = tags.Add(new OpenApiTag
        {
            Name = "Reports",
            Description = "Admin-only operational and financial reports.",
        });

        return tags;
    }

    private static int CompareTags(OpenApiTag left, OpenApiTag right)
    {
        int rankComparison = GetTagRank(left.Name).CompareTo(GetTagRank(right.Name));
        return rankComparison != 0
            ? rankComparison
            : string.CompareOrdinal(left.Name, right.Name);
    }

    private static int GetTagRank(string? name)
    {
        int index = Array.IndexOf(_tagOrder, name);
        return index < 0 ? int.MaxValue : index;
    }

    private static Task TransformOperation(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        bool allowsAnonymous = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<AllowAnonymousAttribute>()
            .Any();
        if (allowsAnonymous)
        {
            // An empty array removes the document-level Bearer requirement.
            operation.Security = [];
        }

        SetOperationId(operation, context);
        ApplyXmlDocumentation(operation, context);
        string[] roles = GetRoles(context);
        AddRoles(operation, roles);
        AppendRoleDescription(operation, roles);
        if (context.Document is { } document)
        {
            AddSecurityResponses(operation, roles, document);
            AddRateLimitResponse(operation, context, document);
        }

        MarkRequestBodyRequired(operation);
        MarkRequestBodyRequired(operation);
        ApplyQueryParameterMetadata(operation);
        NormalizeResponseContentTypes(operation);

        return Task.CompletedTask;
    }

    private static void MarkRequestBodyRequired(OpenApiOperation operation)
    {
        if (operation.RequestBody is not OpenApiRequestBody requestBody)
        {
            return;
        }

        requestBody.Required = true;
        IDictionary<string, OpenApiMediaType>? content = requestBody.Content;
        if (content is null
            || !content.TryGetValue("application/json", out OpenApiMediaType? mediaType)
            || mediaType is null)
        {
            return;
        }

        content.Clear();
        content["application/json"] = mediaType;

        if (mediaType.Schema is not OpenApiSchema schema
            || schema.OneOf is not { Count: > 0 } oneOf)
        {
            return;
        }

        IOpenApiSchema[] nonNullSchemas =
            [.. oneOf.Where(candidate => !IsNullSchema(candidate))];
        if (nonNullSchemas.Length == 1)
        {
            mediaType.Schema = nonNullSchemas[0];
        }
    }

    private static void ApplyQueryParameterMetadata(OpenApiOperation operation)
    {
        if (operation.Parameters is null)
        {
            return;
        }

        foreach (IOpenApiParameter parameter in operation.Parameters)
        {
            if (parameter is not OpenApiParameter concreteParameter
                || concreteParameter.In != ParameterLocation.Query)
            {
                continue;
            }

            switch (concreteParameter.Name)
            {
                case "date":
                    concreteParameter.Required = true;
                    concreteParameter.Description = "Park-local date in yyyy-MM-dd format.";
                    break;
                case "month":
                    concreteParameter.Required = true;
                    concreteParameter.Description = "Month number from 1 to 12.";
                    break;
                case "year":
                    concreteParameter.Required = true;
                    concreteParameter.Description = "Year from 2000 to 2100.";
                    break;
                case "page":
                    concreteParameter.Description = "Page number, starting at 1.";
                    break;
                case "pageSize":
                    concreteParameter.Description = "Page size. Allowed values: 10, 30, or 100.";
                    break;
                case "search":
                    concreteParameter.Description =
                        "Optional search term. Trimmed and limited to 255 characters.";
                    break;
                case "rideId":
                    concreteParameter.Description = "Ride identifier. Must be a valid GUID.";
                    break;
            }
        }
    }

    private static void SetOperationId(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context)
    {
        if (context.Description.ActionDescriptor is ControllerActionDescriptor controllerAction)
        {
            operation.OperationId =
                $"{controllerAction.ControllerName}_{controllerAction.ActionName}";
            return;
        }

        string method = context.Description.HttpMethod ?? "request";
        string path = context.Description.RelativePath ?? "unknown";
        operation.OperationId = $"{method}_{path}"
            .Replace('/', '_')
            .Replace('{', '_')
            .Replace('}', '_');
    }

    private static void ApplyXmlDocumentation(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context)
    {
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor controllerAction)
        {
            return;
        }

        Type? declaringType = controllerAction.MethodInfo.DeclaringType;
        string? typeName = declaringType?.FullName;
        if (typeName is null || _xmlDocumentation.Value is not { } documentation)
        {
            return;
        }

        IEnumerable<XElement>? members = documentation.Root?
            .Element("members")?
            .Elements("member");
        if (members is null)
        {
            return;
        }

        string memberName = $"M:{typeName}.{controllerAction.MethodInfo.Name}";
        XElement? member = members.FirstOrDefault(element => element
            .Attribute("name")?
            .Value
            .StartsWith(memberName, StringComparison.Ordinal) == true);
        if (member is null)
        {
            return;
        }

        string? summary = GetXmlText(member.Element("summary"));
        string? remarks = GetXmlText(member.Element("remarks"));
        if (!string.IsNullOrWhiteSpace(summary))
        {
            operation.Summary = summary;
        }

        if (!string.IsNullOrWhiteSpace(remarks))
        {
            operation.Description = remarks;
        }
    }

    private static XDocument? LoadXmlDocumentation()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "AetheriaPark.API.xml");
        return File.Exists(path) ? XDocument.Load(path) : null;
    }

    private static string? GetXmlText(XElement? element)
    {
        if (element is null)
        {
            return null;
        }

        return Regex.Replace(element.Value, @"\s+", " ").Trim();
    }

    private static string[] GetRoles(OpenApiOperationTransformerContext context)
    {
        IList<object> metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<AllowAnonymousAttribute>().Any())
        {
            return ["Anonymous"];
        }

        var roleSets = metadata
            .OfType<AuthorizeAttribute>()
            .Select(attribute => attribute.Roles)
            .Where(roles => !string.IsNullOrWhiteSpace(roles))
            .Select(roles => roles!
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.Ordinal))
            .ToList();

        if (roleSets.Count == 0)
        {
            return ["Authenticated"];
        }

        HashSet<string> effectiveRoles = roleSets.Aggregate((current, next) =>
            current.Intersect(next, StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal));
        return effectiveRoles.Count == 0
            ? ["Authenticated"]
            : [.. effectiveRoles.Order(StringComparer.Ordinal)];
    }

    private static void AddRoles(OpenApiOperation operation, string[] roles)
    {
        JsonArray rolesArray = new();
        foreach (string role in roles)
        {
            rolesArray.Add(JsonValue.Create(role)!);
        }

        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Extensions["x-roles"] = new JsonNodeExtension(rolesArray);
    }

    private static void AppendRoleDescription(OpenApiOperation operation, string[] roles)
    {
        if (roles.Contains("Anonymous", StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(operation.Description))
            {
                operation.Description = "Anonymous.";
            }

            return;
        }

        string roleText = roles[0] switch
        {
            "Authenticated" => "Requires an authenticated account.",
            _ => $"Requires role: {string.Join(" or ", roles)}.",
        };

        operation.Description = string.IsNullOrWhiteSpace(operation.Description)
            ? roleText
            : $"{operation.Description} {roleText}";
    }

    private static void AddSecurityResponses(
        OpenApiOperation operation,
        string[] roles,
        OpenApiDocument document)
    {
        if (roles.Contains("Anonymous", StringComparer.Ordinal))
        {
            return;
        }

        EnsureProblemDetailsResponse(
            operation,
            "401",
            "Unauthorized. A valid Bearer token is required.",
            document);

        bool hasRestrictedRole = roles.Length == 1
            && roles[0] is "Admin" or "RideOperator";
        if (hasRestrictedRole)
        {
            EnsureProblemDetailsResponse(
                operation,
                "403",
                "Forbidden. The authenticated account lacks the required role.",
                document);
        }
    }

    private static void AddRateLimitResponse(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        OpenApiDocument document)
    {
        bool isRateLimited = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<EnableRateLimitingAttribute>()
            .Any();
        OpenApiResponses? responses = operation.Responses;
        if (!isRateLimited || responses is null || responses.ContainsKey("429"))
        {
            return;
        }

        responses["429"] = new OpenApiResponse
        {
            Description =
                "Too Many Requests. Login is limited to 5 requests per minute per client IP.",
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = CreateProblemDetailsMediaType(document),
            },
            Headers = new Dictionary<string, IOpenApiHeader>
            {
                ["Retry-After"] = new OpenApiHeader
                {
                    Description = "Seconds to wait before retrying.",
                    Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Integer,
                        Format = "int32",
                    },
                },
            },
        };
    }

    private static void EnsureProblemDetailsResponse(
        OpenApiOperation operation,
        string statusCode,
        string description,
        OpenApiDocument document)
    {
        OpenApiResponses? responses = operation.Responses;
        if (responses is null)
        {
            return;
        }

        if (responses.TryGetValue(statusCode, out IOpenApiResponse? existing)
            && existing is OpenApiResponse response)
        {
            if (string.IsNullOrWhiteSpace(response.Description))
            {
                response.Description = description;
            }

            if (response.Content is null || response.Content.Count == 0)
            {
                response.Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/problem+json"] = CreateProblemDetailsMediaType(document),
                };
            }

            return;
        }

        responses[statusCode] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = CreateProblemDetailsMediaType(document),
            },
        };
    }

    private static void NormalizeResponseContentTypes(OpenApiOperation operation)
    {
        OpenApiResponses? responses = operation.Responses;
        if (responses is null)
        {
            return;
        }

        foreach (KeyValuePair<string, IOpenApiResponse> responseEntry in responses)
        {
            if (responseEntry.Value is OpenApiResponse response)
            {
                NormalizeResponseContent(responseEntry.Key, response);
            }
        }
    }

    private static void NormalizeResponseContent(string statusCode, OpenApiResponse response)
    {
        IDictionary<string, OpenApiMediaType>? content = response.Content;
        if (content is null || content.Count == 0)
        {
            return;
        }

        if (!int.TryParse(
                statusCode,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int status))
        {
            return;
        }

        if (status is 204 or 205 or 304)
        {
            content.Clear();
            return;
        }

        string canonicalContentType = status is >= 200 and < 300
            ? "application/json"
            : "application/problem+json";
        OpenApiMediaType mediaType = content.TryGetValue(
                canonicalContentType,
                out OpenApiMediaType? exact)
            ? exact!
            : content.Values.First();
        content.Clear();
        content[canonicalContentType] = mediaType;
    }

    private static OpenApiMediaType CreateProblemDetailsMediaType(OpenApiDocument document) =>
        new()
        {
            Schema = new OpenApiSchemaReference("ProblemDetails", document, null),
        };

    private static Task TransformSchema(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.ParameterDescription is { } parameterDescription)
        {
            ApplyParameterSchema(schema, parameterDescription.Name);
        }

        if (context.JsonPropertyInfo is { } propertyInfo)
        {
            ApplyPropertySchema(schema, propertyInfo.DeclaringType, propertyInfo.Name);
        }
        else
        {
            ApplyTypeSchema(schema, context.JsonTypeInfo.Type);
        }

        return Task.CompletedTask;
    }

    private static void ApplyParameterSchema(OpenApiSchema schema, string? parameterName)
    {
        switch (parameterName)
        {
            case "page":
                schema.Format = "int32";
                schema.Minimum = "1";
                break;
            case "pageSize":
                schema.Format = "int32";
                SetIntegerEnum(schema, 10, 30, 100);
                break;
            case "search":
                schema.MaxLength = 255;
                break;
            case "date":
                schema.Format = "date";
                break;
            case "month":
                schema.Type = JsonSchemaType.Integer;
                schema.Format = "int32";
                schema.Minimum = "1";
                schema.Maximum = "12";
                break;
            case "year":
                schema.Type = JsonSchemaType.Integer;
                schema.Format = "int32";
                schema.Minimum = "2000";
                schema.Maximum = "2100";
                break;
            case "rideId":
                schema.Format = "uuid";
                break;
        }
    }

    private static void ApplyPropertySchema(
        OpenApiSchema schema,
        Type? declaringType,
        string propertyName)
    {
        if (declaringType == typeof(SignInRequest))
        {
            ApplySignInRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(LoginResponse))
        {
            ApplyLoginResponseSchema(schema, propertyName);
        }
        else if (declaringType == typeof(CurrentUserResponse))
        {
            ApplyRoleSchema(schema, propertyName);
        }
        else if (declaringType == typeof(BuyerRequest))
        {
            ApplyBuyerRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(EmployeeRequest))
        {
            ApplyEmployeeRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(EmployeeResponse))
        {
            ApplyRoleSchema(schema, propertyName);
        }
        else if (declaringType == typeof(EmployeeOptionResponse))
        {
            ApplyRoleSchema(schema, propertyName);
        }
        else if (declaringType == typeof(RideRequest))
        {
            ApplyRideRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(RideScheduleRequest))
        {
            ApplyRideScheduleRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(RideScheduleResponse))
        {
            ApplyRideScheduleResponseSchema(schema, propertyName);
        }
        else if (declaringType == typeof(UserCreateRequest))
        {
            ApplyUserCreateRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(UserUpdateRequest))
        {
            ApplyUserUpdateRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(UserStatusRequest))
        {
            ApplyUserStatusRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(UserResponse))
        {
            ApplyRoleSchema(schema, propertyName);
        }
        else if (declaringType == typeof(SaleRequest))
        {
            ApplySaleRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(SaleTicketRequest))
        {
            ApplySaleTicketRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(SaleTicketRescheduleRequest))
        {
            ApplySaleTicketRescheduleRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(TicketCheckInRequest))
        {
            ApplyTicketCheckInRequestSchema(schema, propertyName);
        }
        else if (declaringType == typeof(ReportRideOptionResponse))
        {
            ApplyRideStatusSchema(schema, propertyName, includeRemoved: true);
        }
        else if (declaringType == typeof(OperatorAssignedRideResponse))
        {
            ApplyRideStatusSchema(schema, propertyName, includeRemoved: false);
        }
        else if (declaringType == typeof(TopBuyerResponse))
        {
            ApplyBuyerStatusSchema(schema, propertyName);
        }
        else if (declaringType == typeof(TopSellingRideResponse))
        {
            ApplyRideStatusSchema(schema, propertyName, includeRemoved: true);
        }
    }

    private static void ApplySignInRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "username":
                ApplyString(schema, maxLength: 50, description: "Login username.");
                break;
            case "password":
                ApplyString(schema, maxLength: 128, description: "Account password.");
                break;
        }
    }

    private static void ApplyLoginResponseSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "token":
                schema.Description =
                    "JWT Bearer token. Paste it into the Scalar Authentication panel.";
                break;
            case "employeeName":
                schema.Description = "Employee full name.";
                break;
            case "role":
                SetStringEnum(schema, "Admin", "RideOperator");
                schema.Description = "Employee role.";
                break;
        }
    }

    private static void ApplyBuyerRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "firstName":
                ApplyString(
                    schema,
                    maxLength: 100,
                    description: "Buyer first name. Trimmed; maximum 100 characters.");
                break;
            case "lastName":
                ApplyString(
                    schema,
                    maxLength: 100,
                    description: "Buyer last name. Trimmed; maximum 100 characters.");
                break;
            case "documentNumber":
                ApplyString(
                    schema,
                    maxLength: 30,
                    description: "Unique document number among active buyers.");
                break;
            case "email":
                ApplyString(
                    schema,
                    maxLength: 255,
                    format: "email",
                    description: "Optional valid email address.");
                break;
            case "phone":
                ApplyString(
                    schema,
                    maxLength: 30,
                    description: "Optional contact phone number.");
                break;
        }
    }

    private static void ApplyEmployeeRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "firstName":
                ApplyString(
                    schema,
                    maxLength: 100,
                    description: "Employee first name. Trimmed; maximum 100 characters.");
                break;
            case "lastName":
                ApplyString(
                    schema,
                    maxLength: 100,
                    description: "Employee last name. Trimmed; maximum 100 characters.");
                break;
            case "documentNumber":
                ApplyString(
                    schema,
                    maxLength: 30,
                    description: "Unique document number among active employees.");
                break;
            case "email":
                ApplyString(
                    schema,
                    maxLength: 255,
                    format: "email",
                    description: "Unique employee email address.");
                break;
            case "phone":
                ApplyString(
                    schema,
                    maxLength: 30,
                    description: "Optional contact phone number.");
                break;
            case "role":
                SetStringEnum(schema, "Admin", "RideOperator");
                schema.Description =
                    "Staff role. Admin has full catalog and reporting access; "
                    + "RideOperator is limited to assigned rides.";
                break;
            case "rideIds":
                schema.Description =
                    "Ride assignments for RideOperator employees. Ignored for Admin.";
                break;
        }
    }

    private static void ApplyRideRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "name":
                ApplyString(
                    schema,
                    maxLength: 100,
                    description: "Ride name. Trimmed and unique among active rides.");
                break;
            case "description":
                ApplyString(
                    schema,
                    maxLength: 500,
                    description: "Optional ride description.");
                break;
            case "ticketPrice":
                schema.ExclusiveMinimum = "0";
                schema.Maximum = "99999999.99";
                schema.MultipleOf = 0.01m;
                schema.Description =
                    "Ticket price in the park currency. Greater than zero, "
                    + "at most 99,999,999.99, and at most two decimal places.";
                break;
            case "isActive":
                schema.Description = "Defaults to true.";
                break;
        }
    }

    private static void ApplyRideScheduleRequestSchema(
        OpenApiSchema schema,
        string propertyName)
    {
        switch (propertyName)
        {
            case "dayOfWeek":
                schema.Minimum = "0";
                schema.Maximum = "6";
                SetIntegerEnum(schema, 0, 1, 2, 3, 4, 5, 6);
                schema.Description =
                    "Day of week from Sunday (0) to Saturday (6). "
                    + "Omit or set null for a daily schedule.";
                break;
            case "startTime":
                schema.Description = "Park-local schedule start time.";
                break;
            case "endTime":
                schema.Description = "Park-local schedule end time.";
                break;
            case "slotDurationMinutes":
                schema.Minimum = "1";
                schema.Description = "Fixed slot duration in minutes.";
                break;
            case "slotCapacity":
                schema.Minimum = "1";
                schema.Description = "Capacity per fixed-duration slot.";
                break;
        }
    }

    private static void ApplyRideScheduleResponseSchema(
        OpenApiSchema schema,
        string propertyName)
    {
        if (propertyName == "dayOfWeek")
        {
            SetIntegerEnum(schema, 0, 1, 2, 3, 4, 5, 6);
            schema.Description =
                "Day of week from Sunday (0) to Saturday (6); null means daily.";
        }
    }

    private static void ApplyUserCreateRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "username":
                ApplyString(
                    schema,
                    maxLength: 50,
                    description: "Unique login username.");
                break;
            case "password":
                ApplyPassword(schema);
                break;
            case "isActive":
                RemoveNullType(schema);
                schema.Description = "Whether the account is active. Required.";
                break;
        }
    }

    private static void ApplyUserUpdateRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "username":
                ApplyString(
                    schema,
                    maxLength: 50,
                    description: "Unique login username.");
                break;
            case "password":
                ApplyPassword(schema);
                schema.Description =
                    "Optional. Leave blank or null to keep the current password.";
                break;
            case "isActive":
                RemoveNullType(schema);
                schema.Description = "Whether the account is active. Required.";
                break;
        }
    }

    private static void ApplyUserStatusRequestSchema(OpenApiSchema schema, string propertyName)
    {
        if (propertyName == "isActive")
        {
            RemoveNullType(schema);
            schema.Description = "Whether the account is active. Required.";
        }
    }

    private static void ApplySaleRequestSchema(OpenApiSchema schema, string propertyName)
    {
        switch (propertyName)
        {
            case "buyerId":
                schema.Description = "Buyer identifier.";
                break;
            case "tickets":
                schema.MinItems = 1;
                schema.MaxItems = 50;
                schema.Description = "Tickets to purchase; between 1 and 50.";
                break;
        }
    }

    private static void ApplySaleTicketRequestSchema(
        OpenApiSchema schema,
        string propertyName)
    {
        switch (propertyName)
        {
            case "usageDate":
                schema.Description =
                    "Park-local usage date within the 7-day purchase window.";
                break;
            case "usageTime":
                schema.Description =
                    "Slot start time aligned to the ride's fixed slot duration.";
                break;
        }
    }

    private static void ApplySaleTicketRescheduleRequestSchema(
        OpenApiSchema schema,
        string propertyName)
    {
        switch (propertyName)
        {
            case "usageDate":
                schema.Description = "New park-local usage date.";
                break;
            case "usageTime":
                RemoveNullType(schema);
                schema.Description =
                    "New slot start time. Required; midnight 00:00 is valid.";
                break;
        }
    }

    private static void ApplyTicketCheckInRequestSchema(
        OpenApiSchema schema,
        string propertyName)
    {
        switch (propertyName)
        {
            case "rideId":
                schema.Description = "Ride station selected by the operator.";
                break;
            case "ticketCode":
                schema.MaxLength = 32;
                schema.Description =
                    "Ticket code. Trimmed and matched case-insensitively.";
                break;
        }
    }

    private static void ApplyRoleSchema(OpenApiSchema schema, string propertyName)
    {
        if (propertyName == "role")
        {
            SetStringEnum(schema, "Admin", "RideOperator");
            schema.Description = "Employee role.";
        }
    }

    private static void ApplyRideStatusSchema(
        OpenApiSchema schema,
        string propertyName,
        bool includeRemoved)
    {
        if (propertyName != "status")
        {
            return;
        }

        if (includeRemoved)
        {
            SetStringEnum(schema, "Active", "Inactive", "Removed");
            schema.Description = "Current ride status.";
        }
        else
        {
            SetStringEnum(schema, "Active", "Inactive");
            schema.Description = "Active or inactive assigned ride status.";
        }
    }

    private static void ApplyBuyerStatusSchema(OpenApiSchema schema, string propertyName)
    {
        if (propertyName == "status")
        {
            SetStringEnum(schema, "Active", "Removed");
            schema.Description = "Active or removed buyer status.";
        }
    }

    private static void ApplyTypeSchema(OpenApiSchema schema, Type type)
    {
        if (type == typeof(SignInRequest))
        {
            SetExample(schema, OpenApiExamples.SignInRequest());
        }
        else if (type == typeof(LoginResponse))
        {
            SetExample(schema, OpenApiExamples.LoginResponse());
        }
        else if (type == typeof(BuyerRequest))
        {
            RemoveRequired(schema, "email", "phone");
            SetExample(schema, OpenApiExamples.BuyerRequest());
        }
        else if (type == typeof(EmployeeRequest))
        {
            RemoveRequired(schema, "phone");
            SetExample(schema, OpenApiExamples.EmployeeRequest());
        }
        else if (type == typeof(RideRequest))
        {
            RemoveRequired(schema, "description");
            SetExample(schema, OpenApiExamples.RideRequest());
        }
        else if (type == typeof(RideScheduleRequest))
        {
            RemoveRequired(schema, "dayOfWeek");
            SetExample(schema, OpenApiExamples.RideScheduleRequest());
        }
        else if (type == typeof(UserUpdateRequest))
        {
            RemoveRequired(schema, "password");
        }
        else if (type == typeof(SaleRequest))
        {
            SetExample(schema, OpenApiExamples.SaleRequest());
        }
        else if (type == typeof(TicketCheckInRequest))
        {
            SetExample(schema, OpenApiExamples.TicketCheckInRequest());
        }
        else if (type == typeof(DailyRevenueReportResponse))
        {
            SetExample(schema, OpenApiExamples.DailyRevenueReportResponse());
        }
        else if (type == typeof(TopMonthlyBuyerReportResponse))
        {
            SetExample(schema, OpenApiExamples.TopMonthlyBuyerReportResponse());
        }
        else if (type == typeof(TopSellingRideReportResponse))
        {
            SetExample(schema, OpenApiExamples.TopSellingRideReportResponse());
        }
        else if (type == typeof(ValidationProblemDetails))
        {
            SetExample(schema, OpenApiExamples.ValidationProblemDetails());
        }
        else if (type == typeof(ProblemDetails))
        {
            SetExample(schema, OpenApiExamples.ProblemDetails());
        }
        else if (type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(PagedResult<>))
        {
            AddRequired(schema, "totalPages");
        }
    }

    private static void ApplyPassword(OpenApiSchema schema)
    {
        schema.MinLength = 8;
        schema.MaxLength = 128;
        schema.Description =
            "Password with 8-128 characters, including uppercase, lowercase, "
            + "digit, and special character.";
    }

    private static void ApplyString(
        OpenApiSchema schema,
        int? maxLength = null,
        int? minLength = null,
        string? format = null,
        string? description = null)
    {
        if (maxLength is not null)
        {
            schema.MaxLength = maxLength;
        }

        if (minLength is not null)
        {
            schema.MinLength = minLength;
        }

        if (format is not null)
        {
            schema.Format = format;
        }

        if (description is not null)
        {
            schema.Description = description;
        }
    }

    private static void RemoveNullType(OpenApiSchema schema)
    {
        if (schema.Type is JsonSchemaType type)
        {
            schema.Type = type & ~JsonSchemaType.Null;
        }
    }

    private static void SetStringEnum(OpenApiSchema schema, params string[] values) =>
        schema.Enum = [.. values.Select(value => (JsonNode)JsonValue.Create(value)!)];

    private static void SetIntegerEnum(OpenApiSchema schema, params int[] values) =>
        schema.Enum = [.. values.Select(value => (JsonNode)JsonValue.Create(value)!)];

    private static void RemoveRequired(OpenApiSchema schema, params string[] propertyNames)
    {
        if (schema.Required is null)
        {
            return;
        }

        foreach (string propertyName in propertyNames)
        {
            _ = schema.Required.Remove(propertyName);
        }
    }

    private static void AddRequired(OpenApiSchema schema, string propertyName)
    {
        schema.Required ??= new HashSet<string>(StringComparer.Ordinal);
        _ = schema.Required.Add(propertyName);
    }

    private static void SetExample(OpenApiSchema schema, JsonNode example) =>
        schema.Examples = [example];

    private static bool IsNullSchema(IOpenApiSchema schema) =>
        schema is OpenApiSchema concrete && concrete.Type == JsonSchemaType.Null;
}
