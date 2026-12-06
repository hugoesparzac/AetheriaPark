using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Rides;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Rides;

[ApiController]
[Route("api/rides/{rideId:guid}/schedules")]
[Authorize]
public sealed class RideSchedulesController(
    RideScheduleService rideScheduleService,
    RideScheduleRequestValidator rideScheduleRequestValidator) : AetheriaParkControllerBase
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
        List<RideScheduleResponse> schedules = await rideScheduleService.GetByRideAsync(
            rideId,
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            cancellationToken);
        return Ok(schedules);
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
        ActionResult? validationProblem =
            await ValidateRequestAsync(rideScheduleRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        RideScheduleResponse response = await rideScheduleService.AddAsync(
            rideId,
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            request!,
            cancellationToken);
        return Created(
            new Uri(
                $"/api/rides/{rideId}/schedules/{response.Id}",
                UriKind.Relative),
            response);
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
        ActionResult? validationProblem =
            await ValidateRequestAsync(rideScheduleRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        RideScheduleResponse response = await rideScheduleService.UpdateAsync(
            rideId,
            scheduleId,
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            request!,
            cancellationToken);
        return Ok(response);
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
        await rideScheduleService.RemoveAsync(
            rideId,
            scheduleId,
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            cancellationToken);
        return NoContent();
    }
}
