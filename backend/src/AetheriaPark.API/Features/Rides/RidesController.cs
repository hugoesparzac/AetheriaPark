using AetheriaPark.Business.Features.Rides;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Rides;

[ApiController]
[Route("api/rides")]
[Authorize]
public sealed class RidesController(
    RideService rideService,
    RideRequestValidator rideRequestValidator) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<RideResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RideResponse>>> GetRides(
        CancellationToken cancellationToken)
    {
        string role = User.FindFirst("role")?.Value ?? string.Empty;
        Guid employeeId = GetActorEmployeeId() ?? Guid.Empty;
        IReadOnlyList<RideResponse> rides = await rideService.GetAllAsync(
            role,
            employeeId,
            cancellationToken);
        return Ok(rides);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<RideResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RideResponse>> GetRide(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            string role = User.FindFirst("role")?.Value ?? string.Empty;
            Guid employeeId = GetActorEmployeeId() ?? Guid.Empty;
            RideResponse ride = await rideService.GetByIdAsync(
                id,
                role,
                employeeId,
                cancellationToken);
            return Ok(ride);
        }
        catch (RideAccessDeniedException)
        {
            return Forbid();
        }
        catch (RideNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Atracción no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<RideResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RideResponse>> CreateRide(
        [FromBody] RideRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await rideRequestValidator.ValidateAsync(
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
            RideResponse response = await rideService.CreateAsync(request, cancellationToken);
            return Created(
                new Uri($"/api/rides/{response.Id}", UriKind.Relative),
                response);
        }
        catch (RideNameConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Nombre duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<RideResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RideResponse>> UpdateRide(
        Guid id,
        [FromBody] RideRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await rideRequestValidator.ValidateAsync(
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
            string role = User.FindFirst("role")?.Value ?? string.Empty;
            Guid employeeId = GetActorEmployeeId() ?? Guid.Empty;
            RideResponse response = await rideService.UpdateAsync(
                id,
                role,
                employeeId,
                request,
                cancellationToken);
            return Ok(response);
        }
        catch (RideAccessDeniedException)
        {
            return Forbid();
        }
        catch (RideNameConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Nombre duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (RideConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (RideNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Atracción no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteRide(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            await rideService.DeleteAsync(id, cancellationToken);
            return NoContent();
        }
        catch (RideConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (RideNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Atracción no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
    }

    private Guid? GetActorEmployeeId() =>
        Guid.TryParse(User.FindFirst("sub")?.Value, out Guid employeeId)
            ? employeeId
            : null;

    private ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
