using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetContextTests
{
    [Fact]
    public async Task GetContext_UsesParkLocalDateAndTimeZone()
    {
        // Arrange
        (ReportService reportService, _) = CreateFixture(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));

        // Act
        ReportContextResponse context = await reportService.GetContextAsync(
            CancellationToken.None);

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 7), context.ParkDate);
        Assert.Equal("America/Mexico_City", context.ParkTimeZone);
        Assert.Empty(context.Rides);
    }

    private static (ReportService Service, FakeReportRepository Repository) CreateFixture(
        DateTimeOffset utcNow)
    {
        ParkClock parkClock = new(
            new FixedTimeProvider(utcNow),
            Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" }));
        FakeReportRepository repository = new();
        return (new ReportService(repository, parkClock), repository);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeReportRepository : IReportRepository
    {
        public List<ReportRideOptionRow> RideOptions { get; set; } = [];

        public Task<List<ReportRideOptionRow>> GetRideOptionsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult(RideOptions);

        public Task<ReportRideOptionRow?> FindRideAsync(
            Guid rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult<ReportRideOptionRow?>(null);

        public Task<int> CountDailyTicketsAsync(
            DateTimeOffset start,
            DateTimeOffset endExclusive,
            Guid? rideId,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<ReportRevenueRow> GetRevenueAsync(
            DateTimeOffset start,
            DateTimeOffset endExclusive,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ReportRevenueRow(0m, 0));

        public Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<List<ReportOperatorRow>>([]);
    }
}
