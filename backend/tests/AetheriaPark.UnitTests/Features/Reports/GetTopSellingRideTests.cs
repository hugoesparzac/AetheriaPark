using System.Globalization;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetTopSellingRideTests
{
    [Fact]
    public async Task GetTopSellingRideToDateAsync_UsesParkNowAsCutoff()
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero));

        // Act
        TopSellingRideReportResponse report =
            await reportService.GetTopSellingRideToDateAsync(CancellationToken.None);

        // Assert
        Assert.Equal(
            DateTimeOffset.Parse("2026-12-16T03:30:00+00:00", CultureInfo.InvariantCulture),
            repository.LastCutoff);
        Assert.Equal(TimeSpan.Zero, repository.LastCutoff!.Value.Offset);
        Assert.Null(report.Ride);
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
