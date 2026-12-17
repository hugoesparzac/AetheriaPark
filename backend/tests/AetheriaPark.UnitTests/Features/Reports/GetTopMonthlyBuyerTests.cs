using System.Globalization;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetTopMonthlyBuyerTests
{
    [Theory]
    [InlineData(12, 2026, "2026-12-01T06:00:00+00:00", "2027-01-01T06:00:00+00:00")]
    [InlineData(2, 2027, "2027-02-01T06:00:00+00:00", "2027-03-01T06:00:00+00:00")]
    [InlineData(2, 2028, "2028-02-01T06:00:00+00:00", "2028-03-01T06:00:00+00:00")]
    [InlineData(12, 2100, "2100-12-01T06:00:00+00:00", "2101-01-01T06:00:00+00:00")]
    public async Task GetTopMonthlyBuyerAsync_UsesParkLocalMonthBoundaries(
        int month,
        int year,
        string expectedStart,
        string expectedEndExclusive)
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 18, 0, 0, TimeSpan.Zero));

        // Act
        TopMonthlyBuyerReportResponse report = await reportService.GetTopMonthlyBuyerAsync(
            month,
            year,
            CancellationToken.None);

        // Assert
        Assert.Equal(month, report.Month);
        Assert.Equal(year, report.Year);
        Assert.Equal(
            DateTimeOffset.Parse(expectedStart, CultureInfo.InvariantCulture),
            repository.LastStart);
        Assert.Equal(
            DateTimeOffset.Parse(expectedEndExclusive, CultureInfo.InvariantCulture),
            repository.LastEndExclusive);
        Assert.Equal(TimeSpan.Zero, repository.LastStart!.Value.Offset);
        Assert.Equal(TimeSpan.Zero, repository.LastEndExclusive!.Value.Offset);
    }

    [Theory]
    [InlineData(false, "Active")]
    [InlineData(true, "Removed")]
    public async Task GetTopMonthlyBuyerAsync_MapsBuyerDetailsAndRemovedStatus(
        bool isRemoved,
        string expectedStatus)
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 18, 0, 0, TimeSpan.Zero));
        var buyerId = Guid.CreateVersion7();
        repository.TopBuyer = new ReportTopBuyerRow(
            buyerId,
            "Ada",
            "Lovelace",
            "BUY-0001",
            3,
            75.75m,
            isRemoved ? new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero) : null);

        // Act
        TopMonthlyBuyerReportResponse report = await reportService.GetTopMonthlyBuyerAsync(
            12,
            2026,
            CancellationToken.None);

        // Assert
        Assert.Equal(12, report.Month);
        Assert.Equal(2026, report.Year);
        Assert.NotNull(report.Buyer);
        Assert.Equal(buyerId, report.Buyer.BuyerId);
        Assert.Equal("Ada Lovelace", report.Buyer.FullName);
        Assert.Equal("BUY-0001", report.Buyer.DocumentNumber);
        Assert.Equal(3, report.Buyer.TicketCount);
        Assert.Equal(75.75m, report.Buyer.NetAmount);
        Assert.Equal(expectedStatus, report.Buyer.Status);
    }

    [Fact]
    public async Task GetTopMonthlyBuyerAsync_WhenNoTickets_ReturnsEmptyReport()
    {
        // Arrange
        (ReportService reportService, _) = CreateFixture(
            new DateTimeOffset(2026, 12, 16, 18, 0, 0, TimeSpan.Zero));

        // Act
        TopMonthlyBuyerReportResponse report = await reportService.GetTopMonthlyBuyerAsync(
            11,
            2026,
            CancellationToken.None);

        // Assert
        Assert.Equal(11, report.Month);
        Assert.Equal(2026, report.Year);
        Assert.Null(report.Buyer);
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
