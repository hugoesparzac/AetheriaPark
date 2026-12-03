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
    UserCreateRequestValidator userCreateRequestValidator,
    UserUpdateRequestValidator userUpdateRequestValidator,
    UserStatusRequestValidator userStatusRequestValidator) : ControllerBase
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
        catch (UserStatusRequiredException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Estado inválido",
                Detail = exception.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> UpdateUser(
        Guid id,
        [FromBody] UserUpdateRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await userUpdateRequestValidator.ValidateAsync(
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

        Guid? actorUserId = GetActorUserId();
        if (actorUserId is null)
        {
            return CreateUnauthorizedProblem();
        }

        try
        {
            UserResponse response = await userService.UpdateAsync(
                id,
                actorUserId.Value,
                request,
                cancellationToken);
            return Ok(response);
        }
        catch (UserNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Cuenta no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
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
        catch (UserSelfDeactivationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Operación no permitida",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (UserConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (UserStatusRequiredException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Estado inválido",
                Detail = exception.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
    }

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> UpdateUserStatus(
        Guid id,
        [FromBody] UserStatusRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await userStatusRequestValidator.ValidateAsync(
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

        Guid? actorUserId = GetActorUserId();
        if (actorUserId is null)
        {
            return CreateUnauthorizedProblem();
        }

        try
        {
            UserResponse response = await userService.UpdateStatusAsync(
                id,
                actorUserId.Value,
                request.IsActive!.Value,
                cancellationToken);
            return Ok(response);
        }
        catch (UserNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Cuenta no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (UserSelfDeactivationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Operación no permitida",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (UserConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteUser(
        Guid id,
        CancellationToken cancellationToken)
    {
        Guid? actorUserId = GetActorUserId();
        if (actorUserId is null)
        {
            return CreateUnauthorizedProblem();
        }

        try
        {
            await userService.DeleteAsync(
                id,
                actorUserId.Value,
                cancellationToken);
            return NoContent();
        }
        catch (UserNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Cuenta no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (UserSelfRemovalException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Operación no permitida",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (UserConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    private Guid? GetActorUserId() =>
        Guid.TryParse(User.FindFirst("userId")?.Value, out Guid userId)
            ? userId
            : null;

    private UnauthorizedObjectResult CreateUnauthorizedProblem() =>
        Unauthorized(new ProblemDetails
        {
            Title = "Sesión inválida",
            Detail = "La sesión no identifica una cuenta de acceso.",
            Status = StatusCodes.Status401Unauthorized,
        });

    private ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
