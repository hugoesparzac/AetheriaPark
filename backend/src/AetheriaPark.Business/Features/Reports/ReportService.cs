using AetheriaPark.Business.Common;
using AetheriaPark.Data.Features.Reports;

namespace AetheriaPark.Business.Features.Reports;

public sealed class ReportService(IReportRepository reportRepository, ParkClock parkClock)
{
    public async Task<ReportContextResponse> GetContextAsync(
        CancellationToken cancellationToken)
    {
        var parkDate = DateOnly.FromDateTime(parkClock.Now.DateTime);
        List<ReportRideOptionRow> rides = await reportRepository.GetRideOptionsAsync(
            cancellationToken);
        return new ReportContextResponse(
            parkDate,
            parkClock.TimeZoneId,
            rides
                .Select(ride => new ReportRideOptionResponse(
                    ride.Id,
                    ride.Name,
                    ToStatus(ride)))
                .ToList());
    }

    public async Task<DailyTicketsReportResponse> GetDailyTicketsAsync(
        DateOnly date,
        Guid? rideId,
        CancellationToken cancellationToken)
    {
        string? rideName = null;
        if (rideId is not null)
        {
            ReportRideOptionRow ride = await reportRepository.FindRideAsync(
                rideId.Value,
                cancellationToken)
                ?? throw new ReportRideNotFoundException("La atracción no existe.");
            rideName = ride.Name;
        }

        DateTimeOffset start = parkClock
            .ToParkInstant(date, TimeOnly.MinValue)
            .ToUniversalTime();
        DateTimeOffset endExclusive = parkClock
            .ToParkInstant(date.AddDays(1), TimeOnly.MinValue)
            .ToUniversalTime();
        int count = await reportRepository.CountDailyTicketsAsync(
            start,
            endExclusive,
            rideId,
            cancellationToken);
        return new DailyTicketsReportResponse(date, rideId, rideName, count);
    }

    public async Task<DailyRevenueReportResponse> GetDailyRevenueAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        DateTimeOffset start = parkClock
            .ToParkInstant(date, TimeOnly.MinValue)
            .ToUniversalTime();
        DateTimeOffset endExclusive = parkClock
            .ToParkInstant(date.AddDays(1), TimeOnly.MinValue)
            .ToUniversalTime();
        ReportRevenueRow revenue = await reportRepository.GetRevenueAsync(
            start,
            endExclusive,
            cancellationToken);
        return new DailyRevenueReportResponse(date, revenue.NetAmount, revenue.SaleCount);
    }

    public async Task<OperatorAssignmentsReportResponse> GetOperatorAssignmentsAsync(
        CancellationToken cancellationToken)
    {
        List<ReportOperatorRow> operatorRows =
            await reportRepository.GetOperatorAssignmentsAsync(cancellationToken);
        var operators = operatorRows
            .Select(operatorRow => new OperatorAssignmentResponse(
                operatorRow.EmployeeId,
                $"{operatorRow.FirstName} {operatorRow.LastName}",
                operatorRow.DocumentNumber,
                operatorRow.Email,
                operatorRow.Rides.Count,
                operatorRow.Rides
                    .Select(ride => new OperatorAssignedRideResponse(
                        ride.RideId,
                        ride.Name,
                        ToRideStatus(ride.IsActive)))
                    .ToList()))
            .ToList();
        int unassignedOperators =
            operatorRows.Count(operatorRow => operatorRow.Rides.Count == 0);
        return new OperatorAssignmentsReportResponse(
            operatorRows.Count,
            unassignedOperators,
            operators);
    }

    public async Task<MonthlyRevenueReportResponse> GetMonthlyRevenueAsync(
        int month,
        int year,
        CancellationToken cancellationToken)
    {
        var firstDay = new DateOnly(year, month, 1);
        DateTimeOffset start = parkClock
            .ToParkInstant(firstDay, TimeOnly.MinValue)
            .ToUniversalTime();
        DateTimeOffset endExclusive = parkClock
            .ToParkInstant(firstDay.AddMonths(1), TimeOnly.MinValue)
            .ToUniversalTime();
        ReportRevenueRow revenue = await reportRepository.GetRevenueAsync(
            start,
            endExclusive,
            cancellationToken);
        return new MonthlyRevenueReportResponse(
            month,
            year,
            revenue.NetAmount,
            revenue.SaleCount);
    }

    public async Task<TopMonthlyBuyerReportResponse> GetTopMonthlyBuyerAsync(
        int month,
        int year,
        CancellationToken cancellationToken)
    {
        var firstDay = new DateOnly(year, month, 1);
        DateTimeOffset start = parkClock
            .ToParkInstant(firstDay, TimeOnly.MinValue)
            .ToUniversalTime();
        DateTimeOffset endExclusive = parkClock
            .ToParkInstant(firstDay.AddMonths(1), TimeOnly.MinValue)
            .ToUniversalTime();
        ReportTopBuyerRow? buyer = await reportRepository.GetTopBuyerAsync(
            start,
            endExclusive,
            cancellationToken);
        TopBuyerResponse? buyerResponse = buyer is null
            ? null
            : new TopBuyerResponse(
                buyer.BuyerId,
                $"{buyer.FirstName} {buyer.LastName}",
                buyer.DocumentNumber,
                buyer.TicketCount,
                buyer.NetAmount,
                buyer.DeletedAt is not null ? "Removed" : "Active");
        return new TopMonthlyBuyerReportResponse(month, year, buyerResponse);
    }

    public async Task<TopSellingRideReportResponse> GetTopSellingRideToDateAsync(
        CancellationToken cancellationToken)
    {
        DateTimeOffset cutoff = parkClock.Now.ToUniversalTime();
        ReportTopRideRow? ride = await reportRepository.GetTopSellingRideAsync(
            cutoff,
            cancellationToken);
        TopSellingRideResponse? rideResponse = ride is null
            ? null
            : new TopSellingRideResponse(
                ride.RideId,
                ride.Name,
                ride.TicketCount,
                ride.NetAmount,
                ToRideStatus(ride));
        return new TopSellingRideReportResponse(rideResponse);
    }

    private static string ToStatus(ReportRideOptionRow ride) =>
        ride.DeletedAt is not null ? "Removed" : ToRideStatus(ride.IsActive);

    private static string ToRideStatus(ReportTopRideRow ride) =>
        ride.DeletedAt is not null ? "Removed" : ToRideStatus(ride.IsActive);

    private static string ToRideStatus(bool isActive) => isActive ? "Active" : "Inactive";
}
