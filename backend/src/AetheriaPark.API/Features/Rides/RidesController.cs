using AetheriaPark.API.Common;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Rides;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Rides;

[ApiController]
[Route("api/rides")]
[Authorize]
public sealed class RidesController(
    RideService rideService,
    RideRequestValidator rideRequestValidator) : AetheriaParkControllerBase
{
    [HttpGet]
    [Authorize(Roles = "Admin,RideOperator")]
    [ProducesResponseType<PagedResult<RideResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<RideResponse>>> GetRides(
        [FromQuery] int page = PageRequest.DefaultPage,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        ActionResult? paginationProblem = ValidatePagination(page, pageSize);
        if (paginationProblem is not null)
        {
            return paginationProblem;
        }

        PagedResult<RideResponse> rides = await rideService.GetPageAsync(
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            page,
            pageSize,
            cancellationToken);
        return Ok(rides);
    }

    [HttpGet("options")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<RideOptionResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RideOptionResponse>>> GetRideOptions(
        CancellationToken cancellationToken)
    {
        List<RideOptionResponse> options =
            await rideService.GetOptionsAsync(cancellationToken);
        return Ok(options);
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
        RideResponse ride = await rideService.GetByIdAsync(
            id,
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            cancellationToken);
        return Ok(ride);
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
        ActionResult? validationProblem =
            await ValidateRequestAsync(rideRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        RideResponse response = await rideService.CreateAsync(request!, cancellationToken);
        return Created(
            new Uri($"/api/rides/{response.Id}", UriKind.Relative),
            response);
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
        ActionResult? validationProblem =
            await ValidateRequestAsync(rideRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        RideResponse response = await rideService.UpdateAsync(
            id,
            ActorRole,
            ActorEmployeeId ?? Guid.Empty,
            request!,
            cancellationToken);
        return Ok(response);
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
        await rideService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
