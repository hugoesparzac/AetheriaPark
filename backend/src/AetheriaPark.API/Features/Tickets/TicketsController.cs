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
    [HttpGet("check-in/rides")]
    [ProducesResponseType<TicketCheckInRideResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<TicketCheckInRideResponse>>> GetCheckInRides(
        CancellationToken cancellationToken)
    {
        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        IReadOnlyList<TicketCheckInRideResponse> rides = await ticketCheckInService.GetRidesAsync(
            employeeId.Value,
            cancellationToken);
        return Ok(rides);
    }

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

        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        TicketCheckInResponse response = await ticketCheckInService.CheckInAsync(
            employeeId.Value,
            request!,
            cancellationToken);
        return Ok(response);
    }

    private UnauthorizedObjectResult CreateUnauthorizedProblem() =>
        Unauthorized(new ProblemDetails
        {
            Title = "Sesión inválida",
            Detail = "La sesión no identifica una cuenta de acceso.",
            Status = StatusCodes.Status401Unauthorized,
        });
}
