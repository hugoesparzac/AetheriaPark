using AetheriaPark.API.Common;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Buyers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Buyers;

[ApiController]
[Route("api/buyers")]
[Authorize(Roles = "Admin")]
public sealed class BuyersController(
    BuyerService buyerService,
    BuyerRequestValidator buyerRequestValidator) : AetheriaParkControllerBase
{
    private const int MaxSearchLength = 255;

    /// <summary>
    /// List buyers with pagination and optional search.
    /// </summary>
    /// <remarks>
    /// Admin only. Search matches name, document, email, or phone; the term is
    /// trimmed and limited to 255 characters.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<BuyerResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<BuyerResponse>>> GetBuyers(
        [FromQuery] string? search,
        [FromQuery] int page = PageRequest.DefaultPage,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        ActionResult? paginationProblem = ValidatePagination(page, pageSize);
        if (paginationProblem is not null)
        {
            return paginationProblem;
        }

        if (search is { Length: > MaxSearchLength })
        {
            ModelState.AddModelError(
                nameof(search),
                "La búsqueda no debe superar 255 caracteres.");
            return BadRequest(CreateValidationProblem());
        }

        PagedResult<BuyerResponse> buyers = await buyerService.GetPageAsync(
            search,
            page,
            pageSize,
            cancellationToken);
        return Ok(buyers);
    }

    /// <summary>
    /// Get a buyer by identifier.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BuyerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BuyerResponse>> GetBuyer(
        Guid id,
        CancellationToken cancellationToken)
    {
        BuyerResponse buyer = await buyerService.GetByIdAsync(id, cancellationToken);
        return Ok(buyer);
    }

    /// <summary>
    /// Create a buyer.
    /// </summary>
    /// <remarks>
    /// Document number must be unique among active buyers, ignoring case.
    /// </remarks>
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
        ActionResult? validationProblem =
            await ValidateRequestAsync(buyerRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        BuyerResponse response = await buyerService.CreateAsync(request!, cancellationToken);
        return Created(
            new Uri($"/api/buyers/{response.Id}", UriKind.Relative),
            response);
    }

    /// <summary>
    /// Update a buyer.
    /// </summary>
    /// <remarks>
    /// Document number must remain unique among active buyers, ignoring case.
    /// </remarks>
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
        ActionResult? validationProblem =
            await ValidateRequestAsync(buyerRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        BuyerResponse response = await buyerService.UpdateAsync(
            id,
            request!,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Soft-delete a buyer.
    /// </summary>
    /// <remarks>
    /// Historical sales and tickets retain the buyer reference.
    /// </remarks>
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
        await buyerService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
