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

    [Theory]
    [InlineData(true, false, "Active")]
    [InlineData(false, false, "Inactive")]
    [InlineData(true, true, "Removed")]
    public async Task GetTopSellingRideToDateAsync_MapsRideDetailsAndLifecycleStatus(
        bool isActive,
        bool isRemoved,
        string expectedStatus)
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero));
        var rideId = Guid.CreateVersion7();
        repository.TopRide = new ReportTopRideRow(
            rideId,
            "Carrusel",
            4,
            101.00m,
            isActive,
            isRemoved ? new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero) : null);

        // Act
        TopSellingRideReportResponse report =
            await reportService.GetTopSellingRideToDateAsync(CancellationToken.None);

        // Assert
        Assert.NotNull(report.Ride);
        Assert.Equal(rideId, report.Ride.RideId);
        Assert.Equal("Carrusel", report.Ride.Name);
        Assert.Equal(4, report.Ride.TicketCount);
        Assert.Equal(101.00m, report.Ride.NetRevenue);
        Assert.Equal(expectedStatus, report.Ride.Status);
    }

    [Fact]
    public async Task GetTopSellingRideToDateAsync_WhenNoTickets_ReturnsEmptyReport()
    {
        // Arrange
        (ReportService reportService, _) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero));

        // Act
        TopSellingRideReportResponse report =
            await reportService.GetTopSellingRideToDateAsync(CancellationToken.None);

        // Assert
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
