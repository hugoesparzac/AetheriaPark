using AetheriaPark.API.Common;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Buyers;
using AetheriaPark.Business.Features.Sales;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Sales;

[ApiController]
[Route("api/sales")]
[Authorize(Roles = "RideOperator")]
public sealed class SalesController(
    BuyerService buyerService,
    BuyerRequestValidator buyerRequestValidator,
    SaleRequestValidator saleRequestValidator,
    SaleTicketRescheduleRequestValidator saleTicketRescheduleRequestValidator,
    SaleService saleService) : AetheriaParkControllerBase
{
    private const int BuyerSearchLimit = 20;
    private const int MaxSearchLength = 255;

    /// <summary>
    /// List the operator's accessible sales history.
    /// </summary>
    /// <remarks>
    /// RideOperator only. Search matches ticket code, buyer name, or document
    /// number; the term is trimmed and limited to 255 characters.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<SaleListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<SaleListItemResponse>>> GetSales(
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

        string? normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalizedSearch is { Length: > MaxSearchLength })
        {
            ModelState.AddModelError(
                nameof(search),
                "La búsqueda no debe superar 255 caracteres.");
            return BadRequest(CreateValidationProblem());
        }

        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        PagedResult<SaleListItemResponse> sales = await saleService.GetSalesPageAsync(
            employeeId.Value,
            page,
            pageSize,
            normalizedSearch,
            cancellationToken);
        return Ok(sales);
    }

    /// <summary>
    /// Get an accessible sale with its tickets.
    /// </summary>
    /// <remarks>
    /// Returns 404 for missing or canceled sales and 403 for sales outside the
    /// operator's visibility.
    /// </remarks>
    [HttpGet("{saleId:guid}")]
    [ProducesResponseType<SaleDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SaleDetailResponse>> GetSale(
        Guid saleId,
        CancellationToken cancellationToken)
    {
        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        SaleDetailResponse sale = await saleService.GetSaleAsync(
            employeeId.Value,
            saleId,
            cancellationToken);
        return Ok(sale);
    }

    /// <summary>
    /// Search active buyers for the sale flow.
    /// </summary>
    /// <remarks>
    /// Returns up to 20 matches. The search term is required and limited to
    /// 255 characters.
    /// </remarks>
    [HttpGet("buyers")]
    [ProducesResponseType<BuyerResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<BuyerResponse>>> SearchBuyers(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        string normalizedSearch = search?.Trim() ?? string.Empty;
        if (normalizedSearch.Length == 0)
        {
            ModelState.AddModelError(nameof(search), "Ingresa un término de búsqueda.");
            return BadRequest(CreateValidationProblem());
        }

        if (normalizedSearch.Length > MaxSearchLength)
        {
            ModelState.AddModelError(nameof(search), "El término de búsqueda es demasiado largo.");
            return BadRequest(CreateValidationProblem());
        }

        PagedResult<BuyerResponse> buyers = await buyerService.GetPageAsync(
            normalizedSearch,
            1,
            BuyerSearchLimit,
            cancellationToken);
        return Ok(buyers.Items);
    }

    /// <summary>
    /// Quick-register a buyer during a sale.
    /// </summary>
    /// <remarks>
    /// Uses the same validation and uniqueness rules as the buyer directory.
    /// </remarks>
    [HttpPost("buyers")]
    [ProducesResponseType<BuyerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BuyerResponse>> QuickRegisterBuyer(
        [FromBody] BuyerRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem = await ValidateRequestAsync(
            buyerRequestValidator,
            request,
            cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        BuyerResponse response = await buyerService.CreateAsync(request!, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>
    /// Get the park date and 7-day sale window.
    /// </summary>
    [HttpGet("context")]
    [ProducesResponseType<SaleContextResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<SaleContextResponse> GetContext()
    {
        if (ActorEmployeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        return Ok(saleService.GetContext());
    }

    /// <summary>
    /// List active rides assigned to the operator for selling.
    /// </summary>
    [HttpGet("rides")]
    [ProducesResponseType<SaleRideResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SaleRideResponse>>> GetAvailableRides(
        CancellationToken cancellationToken)
    {
        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        IReadOnlyList<SaleRideResponse> rides = await saleService.GetAvailableRidesAsync(
            employeeId.Value,
            cancellationToken);
        return Ok(rides);
    }

    /// <summary>
    /// List sale slots for a ride and date.
    /// </summary>
    /// <remarks>
    /// The date must be within the current park date and 7-day window. Remaining
    /// capacity excludes non-canceled tickets for the slot.
    /// </remarks>
    [HttpGet("rides/{rideId:guid}/slots")]
    [ProducesResponseType<SaleSlotResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SaleSlotResponse>>> GetSlots(
        Guid rideId,
        [FromQuery] DateOnly date,
        CancellationToken cancellationToken)
    {
        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        IReadOnlyList<SaleSlotResponse> slots = await saleService.GetSlotsAsync(
            employeeId.Value,
            rideId,
            date,
            cancellationToken);
        return Ok(slots);
    }

    /// <summary>
    /// Create a sale with one or more tickets.
    /// </summary>
    /// <remarks>
    /// Between 1 and 50 tickets. Usage dates must be within 7 days, and each
    /// slot must exist with remaining capacity.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<SaleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SaleResponse>> CreateSale(
        [FromBody] SaleRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem = await ValidateRequestAsync(
            saleRequestValidator,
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

        SaleResponse response = await saleService.CreateSaleAsync(
            employeeId.Value,
            request!,
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>
    /// Reschedule a ticket once.
    /// </summary>
    /// <remarks>
    /// More than 24 hours before use, operator assigned to the ride, target slot
    /// available, and ride active.
    /// </remarks>
    [HttpPost("{saleId:guid}/tickets/{ticketId:guid}/reschedule")]
    [ProducesResponseType<SaleTicketResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SaleTicketResponse>> RescheduleTicket(
        Guid saleId,
        Guid ticketId,
        [FromBody] SaleTicketRescheduleRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem = await ValidateRequestAsync(
            saleTicketRescheduleRequestValidator,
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

        SaleTicketResponse response = await saleService.RescheduleTicketAsync(
            employeeId.Value,
            saleId,
            ticketId,
            request!,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Cancel a ticket and recalculate the sale.
    /// </summary>
    /// <remarks>
    /// More than 24 hours before use and not checked in. The sale is soft-deleted
    /// when no active tickets remain.
    /// </remarks>
    [HttpDelete("{saleId:guid}/tickets/{ticketId:guid}")]
    [ProducesResponseType<SaleTicketCancellationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SaleTicketCancellationResponse>> CancelTicket(
        Guid saleId,
        Guid ticketId,
        CancellationToken cancellationToken)
    {
        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        SaleTicketCancellationResponse response = await saleService.CancelTicketAsync(
            employeeId.Value,
            saleId,
            ticketId,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Cancel an entire sale atomically.
    /// </summary>
    /// <remarks>
    /// All active tickets must be eligible; otherwise no sale or ticket data is
    /// modified.
    /// </remarks>
    [HttpDelete("{saleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelSale(
        Guid saleId,
        CancellationToken cancellationToken)
    {
        Guid? employeeId = ActorEmployeeId;
        if (employeeId is null)
        {
            return CreateUnauthorizedProblem();
        }

        await saleService.CancelSaleAsync(
            employeeId.Value,
            saleId,
            cancellationToken);
        return NoContent();
    }

    private UnauthorizedObjectResult CreateUnauthorizedProblem() =>
        Unauthorized(new ProblemDetails
        {
            Title = "Sesión inválida",
            Detail = "La sesión no identifica una cuenta de acceso.",
            Status = StatusCodes.Status401Unauthorized,
        });
}
