using System.Globalization;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetMonthlyRevenueTests
{
    [Theory]
    [InlineData(12, 2026, "2026-12-01T06:00:00+00:00", "2027-01-01T06:00:00+00:00")]
    [InlineData(2, 2027, "2027-02-01T06:00:00+00:00", "2027-03-01T06:00:00+00:00")]
    [InlineData(2, 2028, "2028-02-01T06:00:00+00:00", "2028-03-01T06:00:00+00:00")]
    [InlineData(12, 2100, "2100-12-01T06:00:00+00:00", "2101-01-01T06:00:00+00:00")]
    public async Task GetMonthlyRevenueAsync_UsesParkLocalMonthBoundaries(
        int month,
        int year,
        string expectedStart,
        string expectedEndExclusive)
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 18, 0, 0, TimeSpan.Zero));
        repository.Revenue = new ReportRevenueRow(250.75m, 3);

        // Act
        MonthlyRevenueReportResponse report = await reportService.GetMonthlyRevenueAsync(
            month,
            year,
            CancellationToken.None);

        // Assert
        Assert.Equal(month, report.Month);
        Assert.Equal(year, report.Year);
        Assert.Equal(250.75m, report.NetAmount);
        Assert.Equal(3, report.SaleCount);
        Assert.Equal(
            DateTimeOffset.Parse(expectedStart, CultureInfo.InvariantCulture),
            repository.LastStart);
        Assert.Equal(
            DateTimeOffset.Parse(expectedEndExclusive, CultureInfo.InvariantCulture),
            repository.LastEndExclusive);
        Assert.Equal(TimeSpan.Zero, repository.LastStart!.Value.Offset);
        Assert.Equal(TimeSpan.Zero, repository.LastEndExclusive!.Value.Offset);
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
        public ReportRevenueRow Revenue { get; set; } = new(0m, 0);

        public DateTimeOffset? LastStart { get; private set; }

        public DateTimeOffset? LastEndExclusive { get; private set; }

        public Task<List<ReportRideOptionRow>> GetRideOptionsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<List<ReportRideOptionRow>>([]);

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
            CancellationToken cancellationToken)
        {
            LastStart = start;
            LastEndExclusive = endExclusive;
            return Task.FromResult(Revenue);
        }

        public Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<List<ReportOperatorRow>>([]);
    }
}
