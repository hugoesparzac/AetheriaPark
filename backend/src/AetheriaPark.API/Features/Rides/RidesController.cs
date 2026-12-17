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
    /// <summary>
    /// List rides visible to the current role.
    /// </summary>
    /// <remarks>
    /// Admins see the catalog; RideOperators see only assigned rides.
    /// </remarks>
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

    /// <summary>
    /// List ride options for selection controls.
    /// </summary>
    /// <remarks>
    /// Admin only; unpaged.
    /// </remarks>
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

    /// <summary>
    /// Get a ride by identifier.
    /// </summary>
    /// <remarks>
    /// RideOperators can only read assigned rides.
    /// </remarks>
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

    /// <summary>
    /// Create a ride.
    /// </summary>
    /// <remarks>
    /// Name is unique ignoring case among active rides; price must be positive
    /// with at most two decimal places.
    /// </remarks>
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

    /// <summary>
    /// Update a ride.
    /// </summary>
    /// <remarks>
    /// RideOperators can only edit assigned rides.
    /// </remarks>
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

    /// <summary>
    /// Soft-delete a ride.
    /// </summary>
    /// <remarks>
    /// Clears active operator assignments and soft-deletes active schedules.
    /// </remarks>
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
