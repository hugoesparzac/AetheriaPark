using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Auth;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AetheriaPark.API.Features.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthenticationService authenticationService,
    JwtTokenIssuer tokenIssuer,
    SignInRequestValidator signInRequestValidator) : ControllerBase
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
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await signInRequestValidator.ValidateAsync(
            request,
            cancellationToken);
        if (!validation.IsValid)
        {
            foreach (ValidationFailure failure in validation.Errors)
            {
                ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
            }

            return BadRequest(CreateValidationProblem());
        }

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

    private ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
