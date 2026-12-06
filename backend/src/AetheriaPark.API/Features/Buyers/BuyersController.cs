using AetheriaPark.Business.Features.Buyers;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Buyers;

[ApiController]
[Route("api/buyers")]
[Authorize(Roles = "Admin")]
public sealed class BuyersController(
    BuyerService buyerService,
    BuyerRequestValidator buyerRequestValidator) : ControllerBase
{
    private const int MaxSearchLength = 255;

    [HttpGet]
    [ProducesResponseType<BuyerResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<BuyerResponse>>> GetBuyers(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (search is { Length: > MaxSearchLength })
        {
            ModelState.AddModelError(
                nameof(search),
                "La búsqueda no debe superar 255 caracteres.");
            return BadRequest(CreateValidationProblem());
        }

        List<BuyerResponse> buyers = await buyerService.GetAllAsync(search, cancellationToken);
        return Ok(buyers);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BuyerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BuyerResponse>> GetBuyer(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            BuyerResponse buyer = await buyerService.GetByIdAsync(id, cancellationToken);
            return Ok(buyer);
        }
        catch (BuyerNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Comprador no encontrado",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
    }

    [HttpPost]
    [ProducesResponseType<BuyerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BuyerResponse>> CreateBuyer(
        [FromBody] BuyerRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await buyerRequestValidator.ValidateAsync(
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
            BuyerResponse response = await buyerService.CreateAsync(request, cancellationToken);
            return Created(
                new Uri($"/api/buyers/{response.Id}", UriKind.Relative),
                response);
        }
        catch (BuyerDocumentConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Documento duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (BuyerConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<BuyerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BuyerResponse>> UpdateBuyer(
        Guid id,
        [FromBody] BuyerRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await buyerRequestValidator.ValidateAsync(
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
            BuyerResponse response = await buyerService.UpdateAsync(
                id,
                request,
                cancellationToken);
            return Ok(response);
        }
        catch (BuyerNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Comprador no encontrado",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (BuyerDocumentConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Documento duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (BuyerConcurrencyConflictException exception)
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
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteBuyer(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            await buyerService.DeleteAsync(id, cancellationToken);
            return NoContent();
        }
        catch (BuyerNotFoundException exception)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Comprador no encontrado",
                Detail = exception.Message,
                Status = StatusCodes.Status404NotFound,
            });
        }
        catch (BuyerConcurrencyConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Conflicto de actualización",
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
