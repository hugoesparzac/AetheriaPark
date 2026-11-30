using AetheriaPark.Business.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthenticationService authenticationService,
    JwtTokenIssuer tokenIssuer) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] SignInRequest request,
        CancellationToken cancellationToken)
    {
        AuthenticatedUser? user = await authenticationService.AuthenticateAsync(
            request.Username,
            request.Password,
            cancellationToken);

        if (user is null)
        {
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
        string role = User.FindFirst("role")?.Value ?? string.Empty;
        return Ok(new CurrentUserResponse(employeeName, role));
    }
}
