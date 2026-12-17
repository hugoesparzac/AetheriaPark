using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Reports;
using AetheriaPark.Data.Features.Reports;
using Microsoft.Extensions.Options;

namespace AetheriaPark.UnitTests.Features.Reports;

public sealed class GetOperatorAssignmentsTests
{
    [Fact]
    public async Task GetOperatorAssignmentsAsync_MapsOperatorsRidesAndSummaryTotals()
    {
        // Arrange
        var graceId = Guid.CreateVersion7();
        var adaId = Guid.CreateVersion7();
        var carruselId = Guid.CreateVersion7();
        var ruedaId = Guid.CreateVersion7();
        FakeReportRepository repository = new()
        {
            Operators =
            [
                new ReportOperatorRow(
                    graceId,
                    "Grace",
                    "Hopper",
                    "EMP-001",
                    "grace.hopper@aetheria.park",
                    [
                        new ReportOperatorRideRow(carruselId, "Carrusel", IsActive: true),
                        new ReportOperatorRideRow(ruedaId, "Rueda", IsActive: false),
                    ]),
                new ReportOperatorRow(
                    adaId,
                    "Ada",
                    "Lovelace",
                    "EMP-002",
                    "ada.lovelace@aetheria.park",
                    []),
            ],
        };
        ReportService reportService = CreateService(repository);

        // Act
        OperatorAssignmentsReportResponse report =
            await reportService.GetOperatorAssignmentsAsync(CancellationToken.None);

        // Assert
        Assert.Equal(2, report.TotalOperators);
        Assert.Equal(1, report.UnassignedOperators);
        Assert.Collection(
            report.Operators,
            grace =>
            {
                Assert.Equal(graceId, grace.EmployeeId);
                Assert.Equal("Grace Hopper", grace.FullName);
                Assert.Equal("EMP-001", grace.DocumentNumber);
                Assert.Equal("grace.hopper@aetheria.park", grace.Email);
                Assert.Equal(2, grace.AssignedRideCount);
                Assert.Collection(
                    grace.Rides,
                    carrusel =>
                    {
                        Assert.Equal(carruselId, carrusel.RideId);
                        Assert.Equal("Carrusel", carrusel.Name);
                        Assert.Equal("Active", carrusel.Status);
                    },
                    rueda =>
                    {
                        Assert.Equal(ruedaId, rueda.RideId);
                        Assert.Equal("Rueda", rueda.Name);
                        Assert.Equal("Inactive", rueda.Status);
                    });
            },
            ada =>
            {
                Assert.Equal(adaId, ada.EmployeeId);
                Assert.Equal("Ada Lovelace", ada.FullName);
                Assert.Equal("EMP-002", ada.DocumentNumber);
                Assert.Equal("ada.lovelace@aetheria.park", ada.Email);
                Assert.Equal(0, ada.AssignedRideCount);
                Assert.Empty(ada.Rides);
            });
    }

    [Fact]
    public async Task GetOperatorAssignmentsAsync_WhenNoOperators_ReturnsZeroTotalsAndEmptyList()
    {
        // Arrange
        FakeReportRepository repository = new();
        ReportService reportService = CreateService(repository);

        // Act
        OperatorAssignmentsReportResponse report =
            await reportService.GetOperatorAssignmentsAsync(CancellationToken.None);

        // Assert
        Assert.Equal(0, report.TotalOperators);
        Assert.Equal(0, report.UnassignedOperators);
        Assert.Empty(report.Operators);
    }

    private static ReportService CreateService(FakeReportRepository repository) =>
        new(
            repository,
            new ParkClock(
                new FixedTimeProvider(new DateTimeOffset(2026, 12, 16, 3, 30, 0, TimeSpan.Zero)),
                Options.Create(new ParkOptions { TimeZoneId = "America/Mexico_City" })));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeReportRepository : IReportRepository
    {
        public List<ReportOperatorRow> Operators { get; set; } = [];

        public Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult(Operators);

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
            CancellationToken cancellationToken) =>
            Task.FromResult(new ReportRevenueRow(0m, 0));
    }
}
