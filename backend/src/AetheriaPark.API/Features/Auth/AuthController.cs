using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AetheriaPark.API.Features.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthenticationService authenticationService,
    JwtTokenIssuer tokenIssuer,
    SignInRequestValidator signInRequestValidator,
    ILogger<AuthController> logger) : AetheriaParkControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] SignInRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem =
            await ValidateRequestAsync(signInRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        AuthenticatedUser? user = await authenticationService.AuthenticateAsync(
            request!.Username,
            request.Password,
            cancellationToken);

        if (user is null)
        {
            logger.LogWarning("Login rejected for username {Username}.", request!.Username);
            return Unauthorized(new ProblemDetails
            {
                Title = "Credenciales inválidas",
                Detail = "Usuario o contraseña incorrectos.",
                Status = StatusCodes.Status401Unauthorized,
            });
        }

        string token = tokenIssuer.CreateToken(user);
        return Ok(new LoginResponse(token, user.EmployeeName, user.Role.ToString()));
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    public ActionResult<CurrentUserResponse> Me()
    {
        string employeeName = User.Identity?.Name ?? string.Empty;
        string role = ActorRole;
        return Ok(new CurrentUserResponse(employeeName, role));
    }
}
