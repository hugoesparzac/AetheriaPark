using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Tickets;

[ApiController]
[Route("api/tickets")]
[Authorize(Roles = "RideOperator")]
public sealed class TicketsController(
    TicketCheckInService ticketCheckInService,
    TicketCheckInRequestValidator ticketCheckInRequestValidator) : AetheriaParkControllerBase
{
    /// <summary>
    /// List the operator's active stations for check-in.
    /// </summary>
    [HttpGet("check-in/rides")]
    [ProducesResponseType<TicketCheckInRideResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<TicketCheckInRideResponse>>> GetCheckInRides(
        CancellationToken cancellationToken)
    {
        Guid employeeId = ActorEmployeeId
            ?? throw new InvalidOperationException(
                "Authenticated request is missing the employee claim.");
        IReadOnlyList<TicketCheckInRideResponse> rides = await ticketCheckInService.GetRidesAsync(
            employeeId,
            cancellationToken);
        return Ok(rides);
    }

    /// <summary>
    /// Check in a visitor by ticket code.
    /// </summary>
    /// <remarks>
    /// Valid only on the current park date inside the scheduled fixed-duration
    /// slot. Duplicate check-ins conflict.
    /// </remarks>
    [HttpPost("check-in")]
    [ProducesResponseType<TicketCheckInResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TicketCheckInResponse>> CheckIn(
        [FromBody] TicketCheckInRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem = await ValidateRequestAsync(
            ticketCheckInRequestValidator,
            request,
            cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        Guid employeeId = ActorEmployeeId
            ?? throw new InvalidOperationException(
                "Authenticated request is missing the employee claim.");
        TicketCheckInResponse response = await ticketCheckInService.CheckInAsync(
            employeeId,
            request!,
            cancellationToken);
        return Ok(response);
    }
}
