using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetDailyRevenueTests
{
    [Fact]
    public async Task GetDailyRevenueAsync_UsesParkLocalDayBoundaries()
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));
        repository.Revenue = new ReportRevenueRow(101.50m, 2);

        // Act
        DailyRevenueReportResponse report = await reportService.GetDailyRevenueAsync(
            new DateOnly(2026, 12, 7),
            CancellationToken.None);

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 7), report.Date);
        Assert.Equal(101.50m, report.NetAmount);
        Assert.Equal(2, report.SaleCount);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            repository.LastStart);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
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

}
