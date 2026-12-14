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
        DateTimeOffset start = parkClock.ToParkInstant(date, TimeOnly.MinValue);
        DateTimeOffset endExclusive = parkClock.ToParkInstant(date.AddDays(1), TimeOnly.MinValue);
        int count = await reportRepository.CountDailyTicketsAsync(
            start,
            endExclusive,
            rideId,
            cancellationToken);
        return new DailyTicketsReportResponse(date, rideId, null, count);
    }

    private static string ToStatus(ReportRideOptionRow ride) =>
        (ride.DeletedAt is not null, ride.IsActive) switch
        {
            (true, _) => "Removed",
            (false, true) => "Active",
            (false, false) => "Inactive",
        };
}
