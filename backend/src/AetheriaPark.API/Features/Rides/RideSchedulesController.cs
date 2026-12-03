using AetheriaPark.Business.Features.Rides;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Rides;

[ApiController]
[Route("api/rides/{rideId:guid}/schedules")]
[Authorize]
public sealed class RideSchedulesController(
    RideScheduleService rideScheduleService,
    RideScheduleRequestValidator rideScheduleRequestValidator) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<RideScheduleResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RideScheduleResponse>>> GetSchedules(
        Guid rideId,
        CancellationToken cancellationToken)
    {
        try
        {
            string role = User.FindFirst("role")?.Value ?? string.Empty;
            Guid employeeId = GetActorEmployeeId() ?? Guid.Empty;
            List<RideScheduleResponse> schedules = await rideScheduleService.GetByRideAsync(
                rideId,
                role,
                employeeId,
                cancellationToken);
            return Ok(schedules);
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
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<RideScheduleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RideScheduleResponse>> CreateSchedule(
        Guid rideId,
        [FromBody] RideScheduleRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await rideScheduleRequestValidator.ValidateAsync(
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
            RideScheduleResponse response = await rideScheduleService.AddAsync(
                rideId,
                role,
                employeeId,
                request,
                cancellationToken);
            return Created(
                new Uri(
                    $"/api/rides/{rideId}/schedules/{response.Id}",
                    UriKind.Relative),
                response);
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
        catch (RideScheduleOverlapException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Horario superpuesto",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    [HttpPut("{scheduleId:guid}")]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<RideScheduleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RideScheduleResponse>> UpdateSchedule(
        Guid rideId,
        Guid scheduleId,
        [FromBody] RideScheduleRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await rideScheduleRequestValidator.ValidateAsync(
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
            RideScheduleResponse response = await rideScheduleService.UpdateAsync(
                rideId,
                scheduleId,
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
        catch (RideNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Atracción no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (RideScheduleNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Franja no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (RideScheduleOverlapException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Horario superpuesto",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (RideScheduleConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    [HttpDelete("{scheduleId:guid}")]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveSchedule(
        Guid rideId,
        Guid scheduleId,
        CancellationToken cancellationToken)
    {
        try
        {
            string role = User.FindFirst("role")?.Value ?? string.Empty;
            Guid employeeId = GetActorEmployeeId() ?? Guid.Empty;
            await rideScheduleService.RemoveAsync(
                rideId,
                scheduleId,
                role,
                employeeId,
                cancellationToken);
            return NoContent();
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
        catch (RideScheduleNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Franja no encontrada",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (RideScheduleConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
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
