using AetheriaPark.Business.Features.Users;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Users;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public sealed class UsersController(
    UserService userService,
    UserCreateRequestValidator userCreateRequestValidator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<UserResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> GetUsers(
        CancellationToken cancellationToken)
    {
        List<UserResponse> users = await userService.GetAllAsync(cancellationToken);
        return Ok(users);
    }

    [HttpPost]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> CreateUser(
        [FromBody] UserCreateRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await userCreateRequestValidator.ValidateAsync(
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

        try
        {
            UserResponse response = await userService.CreateAsync(request, cancellationToken);
            return Created(
                new Uri($"/api/users/{response.Id}", UriKind.Relative),
                response);
        }
        catch (UserEmployeeNotFoundException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Empleado inválido",
                Detail = exception.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
        catch (UserEmployeeAccountConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Cuenta duplicada",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (UserUsernameConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Usuario duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    private ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
