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
        if (!DateOnly.TryParseExact(
                date,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly parsedDate)
            || parsedDate == DateOnly.MaxValue)
        {
            ModelState.AddModelError(
                nameof(date),
                string.IsNullOrWhiteSpace(date)
                    ? "La fecha es obligatoria."
                    : "La fecha no es válida. Usa el formato AAAA-MM-DD.");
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
}
