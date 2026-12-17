using AetheriaPark.Data.Features.Reports;

namespace AetheriaPark.UnitTests.Features.Reports;

internal sealed class FakeReportRepository : IReportRepository
{
    public List<ReportRideOptionRow> RideOptions { get; set; } = [];

    public ReportRideOptionRow? Ride { get; set; }

    public int DailyTicketCount { get; set; }

    public ReportRevenueRow Revenue { get; set; } = new(0m, 0);

    public List<ReportOperatorRow> Operators { get; set; } = [];

    public ReportTopBuyerRow? TopBuyer { get; set; }

    public ReportTopRideRow? TopRide { get; set; }

    public int CountCalls { get; private set; }

    public DateTimeOffset? LastStart { get; private set; }

    public DateTimeOffset? LastEnd { get; private set; }

    public DateTimeOffset? LastEndExclusive { get; private set; }

    public Guid? LastRideId { get; private set; }

    public DateTimeOffset? LastCutoff { get; private set; }

    public Task<List<ReportRideOptionRow>> GetRideOptionsAsync(
        CancellationToken cancellationToken) =>
        Task.FromResult(RideOptions);

    public Task<ReportRideOptionRow?> FindRideAsync(
        Guid rideId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Ride?.Id == rideId ? Ride : null);

    public Task<int> CountDailyTicketsAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        Guid? rideId,
        CancellationToken cancellationToken)
    {
        CountCalls++;
        LastStart = start;
        LastEnd = endExclusive;
        LastRideId = rideId;
        return Task.FromResult(DailyTicketCount);
    }

    public Task<ReportRevenueRow> GetRevenueAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        CancellationToken cancellationToken)
    {
        LastStart = start;
        LastEndExclusive = endExclusive;
        return Task.FromResult(Revenue);
    }

    public Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
        CancellationToken cancellationToken) =>
        Task.FromResult(Operators);

    public Task<ReportTopBuyerRow?> GetTopBuyerAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        CancellationToken cancellationToken)
    {
        LastStart = start;
        LastEndExclusive = endExclusive;
        return Task.FromResult(TopBuyer);
    }

    public Task<ReportTopRideRow?> GetTopSellingRideAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken)
    {
        LastCutoff = cutoff;
        return Task.FromResult(TopRide);
    }
}
