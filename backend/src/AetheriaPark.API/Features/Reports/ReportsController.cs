using System.Globalization;
using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Reports;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Admin")]
public sealed class ReportsController(ReportService reportService) : AetheriaParkControllerBase
{
    /// <summary>
    /// Get report context with the park date and ride statuses.
    /// </summary>
    /// <remarks>
    /// Removed rides are included so historical per-ride counts reconcile with
    /// the all-rides total.
    /// </remarks>
    [HttpGet("context")]
    [ProducesResponseType<ReportContextResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReportContextResponse>> GetContext(
        CancellationToken cancellationToken)
    {
        ReportContextResponse context = await reportService.GetContextAsync(cancellationToken);
        return Ok(context);
    }

    /// <summary>
    /// Count non-canceled tickets sold on a park date.
    /// </summary>
    /// <remarks>
    /// Counts tickets by purchase timestamp inside the park-local day. The
    /// optional ride filter accepts removed rides.
    /// </remarks>
    [HttpGet("daily-tickets")]
    [ProducesResponseType<DailyTicketsReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DailyTicketsReportResponse>> GetDailyTickets(
        [FromQuery] string? date,
        [FromQuery] string? rideId,
        CancellationToken cancellationToken)
    {
        if (!TryParseReportDate(date, out DateOnly parsedDate))
        {
            return BadRequest(CreateValidationProblem());
        }

        Guid? parsedRideId = null;
        if (!string.IsNullOrWhiteSpace(rideId))
        {
            if (!Guid.TryParse(rideId, out Guid rideGuid))
            {
                ModelState.AddModelError(nameof(rideId), "La atracción no es válida.");
                return BadRequest(CreateValidationProblem());
            }

            parsedRideId = rideGuid;
        }

        DailyTicketsReportResponse report = await reportService.GetDailyTicketsAsync(
            parsedDate,
            parsedRideId,
            cancellationToken);
        return Ok(report);
    }

    /// <summary>
    /// Get net sales revenue and sale count for a park date.
    /// </summary>
    /// <remarks>
    /// Sums non-canceled sales by purchase date in the park time zone. Empty
    /// days return 0.00 and 0.
    /// </remarks>
    [HttpGet("daily-revenue")]
    [ProducesResponseType<DailyRevenueReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DailyRevenueReportResponse>> GetDailyRevenue(
        [FromQuery] string? date,
        CancellationToken cancellationToken)
    {
        if (!TryParseReportDate(date, out DateOnly parsedDate))
        {
            return BadRequest(CreateValidationProblem());
        }

        DailyRevenueReportResponse report = await reportService.GetDailyRevenueAsync(
            parsedDate,
            cancellationToken);
        return Ok(report);
    }

    /// <summary>
    /// Get net sales revenue and sale count for a month.
    /// </summary>
    /// <remarks>
    /// Month must be 1-12 and year must be 2000-2100, using the park time zone.
    /// </remarks>
    [HttpGet("monthly-revenue")]
    [ProducesResponseType<MonthlyRevenueReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<MonthlyRevenueReportResponse>> GetMonthlyRevenue(
        [FromQuery] string? month,
        [FromQuery] string? year,
        CancellationToken cancellationToken)
    {
        bool isMonthValid = TryParseMonth(month, out int parsedMonth);
        bool isYearValid = TryParseYear(year, out int parsedYear);
        if (!isMonthValid || !isYearValid)
        {
            return BadRequest(CreateValidationProblem());
        }

        MonthlyRevenueReportResponse report = await reportService.GetMonthlyRevenueAsync(
            parsedMonth,
            parsedYear,
            cancellationToken);
        return Ok(report);
    }

    /// <summary>
    /// List active operators and their assigned rides.
    /// </summary>
    /// <remarks>
    /// Operators without assignments remain listed. Admin employees and removed
    /// employees or rides are excluded.
    /// </remarks>
    [HttpGet("operator-assignments")]
    [ProducesResponseType<OperatorAssignmentsReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OperatorAssignmentsReportResponse>> GetOperatorAssignments(
        CancellationToken cancellationToken)
    {
        OperatorAssignmentsReportResponse report =
            await reportService.GetOperatorAssignmentsAsync(cancellationToken);
        return Ok(report);
    }

    /// <summary>
    /// Get the top buyer for a month.
    /// </summary>
    /// <remarks>
    /// Ties break by highest net amount, then buyer last name, first name, and
    /// id. Months without tickets return a null buyer.
    /// </remarks>
    [HttpGet("top-monthly-buyer")]
    [ProducesResponseType<TopMonthlyBuyerReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TopMonthlyBuyerReportResponse>> GetTopMonthlyBuyer(
        [FromQuery] string? month,
        [FromQuery] string? year,
        CancellationToken cancellationToken)
    {
        bool isMonthValid = TryParseMonth(month, out int parsedMonth);
        bool isYearValid = TryParseYear(year, out int parsedYear);
        if (!isMonthValid || !isYearValid)
        {
            return BadRequest(CreateValidationProblem());
        }

        TopMonthlyBuyerReportResponse report = await reportService.GetTopMonthlyBuyerAsync(
            parsedMonth,
            parsedYear,
            cancellationToken);
        return Ok(report);
    }

    /// <summary>
    /// Get the top-selling ride to date.
    /// </summary>
    /// <remarks>
    /// Ties break by highest net ticket revenue, then ride name and id. With no
    /// tickets the response contains a null ride.
    /// </remarks>
    [HttpGet("top-selling-ride")]
    [ProducesResponseType<TopSellingRideReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TopSellingRideReportResponse>> GetTopSellingRide(
        CancellationToken cancellationToken)
    {
        TopSellingRideReportResponse report =
            await reportService.GetTopSellingRideToDateAsync(cancellationToken);
        return Ok(report);
    }

    private bool TryParseReportDate(string? date, out DateOnly parsedDate)
    {
        if (!DateOnly.TryParseExact(
                date,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out parsedDate)
            || parsedDate == DateOnly.MaxValue)
        {
            ModelState.AddModelError(
                nameof(date),
                string.IsNullOrWhiteSpace(date)
                    ? "La fecha es obligatoria."
                    : "La fecha no es válida. Usa el formato AAAA-MM-DD.");
            return false;
        }

        return true;
    }

    private bool TryParseMonth(string? month, out int parsedMonth)
    {
        if (!int.TryParse(month, NumberStyles.None, CultureInfo.InvariantCulture, out parsedMonth)
            || parsedMonth is < 1 or > 12)
        {
            ModelState.AddModelError(
                nameof(month),
                string.IsNullOrWhiteSpace(month)
                    ? "El mes es obligatorio."
                    : "El mes no es válido. Debe estar entre 1 y 12.");
            return false;
        }

        return true;
    }

    private bool TryParseYear(string? year, out int parsedYear)
    {
        if (!int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out parsedYear)
            || parsedYear is < 2000 or > 2100)
        {
            ModelState.AddModelError(
                nameof(year),
                string.IsNullOrWhiteSpace(year)
                    ? "El año es obligatorio."
                    : "El año no es válido. Debe estar entre 2000 y 2100.");
            return false;
        }

        return true;
    }
}
