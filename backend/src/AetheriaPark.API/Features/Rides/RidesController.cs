using AetheriaPark.Business.Features.Rides;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Rides;

[ApiController]
[Route("api/rides")]
[Authorize(Roles = "Admin")]
public sealed class RidesController(
    RideService rideService,
    RideRequestValidator rideRequestValidator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<RideResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RideResponse>>> GetRides(
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RideResponse> rides = await rideService.GetAllAsync(cancellationToken);
        return Ok(rides);
    }

    [HttpPost]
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

    private ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
