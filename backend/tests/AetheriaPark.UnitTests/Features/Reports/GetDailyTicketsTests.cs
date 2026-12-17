using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetDailyTicketsTests
{
    [Fact]
    public async Task GetDailyTicketsAsync_UsesParkLocalDayBoundaries()
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));
        repository.DailyTicketCount = 3;

        // Act
        DailyTicketsReportResponse report = await reportService.GetDailyTicketsAsync(
            new DateOnly(2026, 12, 7),
            rideId: null,
            CancellationToken.None);

        // Assert
        Assert.Equal(new DateOnly(2026, 12, 7), report.Date);
        Assert.Null(report.RideId);
        Assert.Null(report.RideName);
        Assert.Equal(3, report.Count);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero),
            repository.LastStart);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 8, 6, 0, 0, TimeSpan.Zero),
            repository.LastEnd);
        Assert.Equal(TimeSpan.Zero, repository.LastStart!.Value.Offset);
        Assert.Equal(TimeSpan.Zero, repository.LastEnd!.Value.Offset);
        Assert.Null(repository.LastRideId);
    }

    [Fact]
    public async Task GetDailyTicketsAsync_RejectsUnknownRide()
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));
        var unknownRideId = Guid.CreateVersion7();
        repository.Ride = null;

        // Act
        ReportRideNotFoundException exception =
            await Assert.ThrowsAsync<ReportRideNotFoundException>(
                () => reportService.GetDailyTicketsAsync(
                    new DateOnly(2026, 12, 7),
                    unknownRideId,
                    CancellationToken.None));

        // Assert
        Assert.Equal("La atracción no existe.", exception.Message);
        Assert.Equal(0, repository.CountCalls);
    }

    [Fact]
    public async Task GetDailyTicketsAsync_AllowsRemovedRide()
    {
        // Arrange
        (ReportService reportService, FakeReportRepository repository) = CreateFixture(
            new DateTimeOffset(2026, 12, 8, 3, 30, 0, TimeSpan.Zero));
        var rideId = Guid.CreateVersion7();
        repository.Ride = new ReportRideOptionRow(
            rideId,
            "Carrusel",
            IsActive: false,
            DeletedAt: new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        repository.DailyTicketCount = 2;

        // Act
        DailyTicketsReportResponse report = await reportService.GetDailyTicketsAsync(
            new DateOnly(2026, 12, 7),
            rideId,
            CancellationToken.None);

        // Assert
        Assert.Equal(rideId, report.RideId);
        Assert.Equal("Carrusel", report.RideName);
        Assert.Equal(2, report.Count);
        Assert.Equal(1, repository.CountCalls);
        Assert.Equal(rideId, repository.LastRideId);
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
        public ReportRideOptionRow? Ride { get; set; }

        public int DailyTicketCount { get; set; }

        public int CountCalls { get; private set; }

        public DateTimeOffset? LastStart { get; private set; }

        public DateTimeOffset? LastEnd { get; private set; }

        public Guid? LastRideId { get; private set; }

        public Task<List<ReportRideOptionRow>> GetRideOptionsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<List<ReportRideOptionRow>>([]);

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
            CancellationToken cancellationToken) =>
            Task.FromResult(new ReportRevenueRow(0m, 0));

        public Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<List<ReportOperatorRow>>([]);
    }
}
