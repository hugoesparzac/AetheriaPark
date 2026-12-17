using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using AetheriaPark.API.Common;
using AetheriaPark.API.Common.OpenApi;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;


Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

    const string FrontendCorsPolicy = "Frontend";

    _ = builder.Services.AddControllers(options =>
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
    _ = builder.Services.AddProblemDetails();
    _ = builder.Services.AddExceptionHandler<DomainExceptionHandler>();
    _ = builder.Services.AddSerilog((services, loggerConfiguration) =>
    {
        _ = loggerConfiguration
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext();

        if (!builder.Environment.IsEnvironment("Testing"))
        {
            _ = loggerConfiguration.WriteTo.File(
                path: "logs/aetheriapark-.log",
                formatProvider: CultureInfo.InvariantCulture,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14);
        }
    });
    _ = builder.Services.Configure<ApiBehaviorOptions>(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            ValidationProblemDetails problem = new(context.ModelState)
            {
                Title = "Datos inválidos",
                Detail = "Revisa los campos del formulario.",
                Status = StatusCodes.Status400BadRequest,
            };
            return new BadRequestObjectResult(problem);
        };
    });
    _ = builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = builder.Configuration.GetValue("ForwardedHeaders:ForwardLimit", 1);

        string[] knownProxies = builder.Configuration
            .GetSection("ForwardedHeaders:KnownProxies")
            .Get<string[]>() ?? [];
        foreach (string proxy in knownProxies)
        {
            if (IPAddress.TryParse(proxy, out IPAddress? address))
            {
                options.KnownProxies.Add(address);
            }
        }

        string[] knownNetworks = builder.Configuration
            .GetSection("ForwardedHeaders:KnownIPNetworks")
            .Get<string[]>() ?? [];
        foreach (string network in knownNetworks)
        {
            if (System.Net.IPNetwork.TryParse(network, out System.Net.IPNetwork parsed))
            {
                options.KnownIPNetworks.Add(parsed);
            }
        }
    });
    _ = builder.Services.AddBusinessServices(builder.Configuration);
    _ = builder.Services.AddHttpContextAccessor();
    _ = builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
    _ = builder.Services
        .AddOptions<JwtOptions>()
        .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
        .Validate(
            options => !string.IsNullOrWhiteSpace(options.Issuer),
            "JWT issuer is not configured.")
        .Validate(
            options => !string.IsNullOrWhiteSpace(options.Audience),
            "JWT audience is not configured.")
        .Validate(
            options => Encoding.UTF8.GetByteCount(options.SigningKey) >= 32,
            "JWT signing key must be at least 32 bytes.")
        .ValidateOnStart();

    _ = builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer();
    _ = builder.Services
        .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
        .Configure<IConfiguration>((options, configuration) =>
        {
            JwtOptions jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
                ?? throw new InvalidOperationException("JWT settings are not configured.");
            if (string.IsNullOrWhiteSpace(jwt.SigningKey))
            {
                throw new InvalidOperationException("JWT signing key is not configured.");
            }

            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = jwt.Audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1),
                NameClaimType = "name",
                RoleClaimType = "role",
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    string? userIdValue = context.Principal?.FindFirst("userId")?.Value;
                    if (!Guid.TryParse(userIdValue, out Guid userId))
                    {
                        context.Fail("Token does not identify a login account.");
                        return;
                    }

                    SessionValidator sessionValidator = context.HttpContext.RequestServices
                        .GetRequiredService<SessionValidator>();
                    AuthenticatedUser? user = await sessionValidator.ValidateAsync(
                        userId,
                        context.HttpContext.RequestAborted);
                    if (user is null)
                    {
                        context.Fail("Login account is inactive or no longer exists.");
                        return;
                    }

                    if (context.Principal?.Identity is not ClaimsIdentity identity)
                    {
                        context.Fail("Token principal is not a claims identity.");
                        return;
                    }

                    foreach (Claim claim in identity.FindAll("role").ToList())
                    {
                        identity.RemoveClaim(claim);
                    }

                    foreach (Claim claim in identity.FindAll("name").ToList())
                    {
                        identity.RemoveClaim(claim);
                    }

                    identity.AddClaim(new Claim("role", user.Role.ToString()));
                    identity.AddClaim(new Claim("name", user.EmployeeName));
                },
                OnChallenge = async context =>
                {
                    context.HandleResponse();
                    context.Response.Headers["WWW-Authenticate"] = "Bearer";
                    await WriteProblemDetailsAsync(
                        context.HttpContext,
                        StatusCodes.Status401Unauthorized,
                        "No autorizado",
                        "Debes iniciar sesión para acceder a este recurso.");
                },
                OnForbidden = async context =>
                {
                    await WriteProblemDetailsAsync(
                        context.HttpContext,
                        StatusCodes.Status403Forbidden,
                        "Acceso denegado",
                        "No tienes permisos para acceder a este recurso.");
                },
            };
        });
    _ = builder.Services.AddAuthorization();
    string[] allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? ["http://localhost:4200"];
    if (allowedOrigins.Length == 0)
    {
        allowedOrigins = ["http://localhost:4200"];
    }

    _ = builder.Services.AddCors(options =>
        options.AddPolicy(FrontendCorsPolicy, policy =>
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));
    _ = builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        _ = options.AddPolicy(
            RateLimitPolicies.Login,
            context => RateLimitPartition.GetFixedWindowLimiter(
                LoginRateLimitPartition.GetKey(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        options.OnRejected = async (context, cancellationToken) =>
        {
            if (context.Lease.TryGetMetadata(
                MetadataName.RetryAfter,
                out TimeSpan retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter =
                    ((long)Math.Ceiling(retryAfter.TotalSeconds)).ToString(
                        NumberFormatInfo.InvariantInfo);
            }

            Microsoft.Extensions.Logging.ILogger logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("AetheriaPark.API.RateLimiting");
            logger.LogWarning(
                "Rate limit rejected request to {Path} from {RemoteIp}.",
                context.HttpContext.Request.Path,
                context.HttpContext.Connection.RemoteIpAddress);

            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            ProblemDetails problem = new()
            {
                Title = "Demasiados intentos",
                Detail = "Espera un minuto antes de volver a intentar.",
                Status = StatusCodes.Status429TooManyRequests,
            };
            await context.HttpContext.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken);
        };
    });
    _ = builder.Services.AddOpenApi(AetheriaParkOpenApi.Configure);

    WebApplication app = builder.Build();

    // Integration tests validate the generated contract in the Testing environment.
    if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
    {
        _ = app.MapOpenApi();
    }

    if (app.Environment.IsDevelopment())
    {
        _ = app.MapScalarApiReference(options => options
            .WithTitle("AetheriaPark API")
            .AddPreferredSecuritySchemes(["Bearer"])
            .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient)
            .WithDefaultOpenFirstTag(true)
            .EnablePersistentAuthentication());
    }

    // Request logging must wrap the exception handler so handled domain errors keep their real status.
    _ = app.UseSerilogRequestLogging(options =>
    {
        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            string? userId = httpContext.User.FindFirst("userId")?.Value;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                diagnosticContext.Set("UserId", userId);
            }

            string? role = httpContext.User.FindFirst("role")?.Value;
            if (!string.IsNullOrWhiteSpace(role))
            {
                diagnosticContext.Set("Role", role);
            }
        };
    });
    _ = app.UseExceptionHandler();
    _ = app.UseForwardedHeaders();
    _ = app.UseCors(FrontendCorsPolicy);
    _ = app.UseRateLimiter();
    if (!app.Environment.IsEnvironment("Testing"))
    {
        _ = app.UseHttpsRedirection();
    }

    _ = app.UseAuthentication();
    _ = app.UseAuthorization();
    _ = app.MapControllers();
    if (app.Environment.IsEnvironment("Testing"))
    {
        _ = app.MapGet("/api/test/unhandled", ThrowUnhandledException);
    }

    await app.Services.InitializeDatabaseAsync();

    await app.RunAsync();
}
catch (Exception exception)
{
    Log.Fatal(exception, "AetheriaPark API terminated unexpectedly.");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}


static async Task WriteProblemDetailsAsync(
    HttpContext httpContext,
    int statusCode,
    string title,
    string detail)
{
    IProblemDetailsService problemDetailsService = httpContext.RequestServices
        .GetRequiredService<IProblemDetailsService>();
    httpContext.Response.StatusCode = statusCode;
    _ = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
    {
        HttpContext = httpContext,
        ProblemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
        },
    });
}


static IResult ThrowUnhandledException() =>
    throw new InvalidOperationException("Unexpected failure.");


public partial class Program;
