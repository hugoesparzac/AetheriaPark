namespace AetheriaPark.Data.Features.Reports;

public interface IReportRepository
{
    Task<List<ReportRideOptionRow>> GetRideOptionsAsync(CancellationToken cancellationToken);

    Task<ReportRideOptionRow?> FindRideAsync(
        Guid rideId,
        CancellationToken cancellationToken);

    Task<int> CountDailyTicketsAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        Guid? rideId,
        CancellationToken cancellationToken);

    Task<ReportRevenueRow> GetRevenueAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        CancellationToken cancellationToken);

    Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
        CancellationToken cancellationToken);

    Task<ReportTopBuyerRow?> GetTopBuyerAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        CancellationToken cancellationToken);

    Task<ReportTopRideRow?> GetTopSellingRideAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken);
}
