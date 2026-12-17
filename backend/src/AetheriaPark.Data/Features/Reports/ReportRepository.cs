using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Reports;

public sealed class ReportRepository(AetheriaParkDbContext dbContext) : IReportRepository
{
    public Task<List<ReportRideOptionRow>> GetRideOptionsAsync(
        CancellationToken cancellationToken) =>
        dbContext.Rides
            .IgnoreQueryFilters()
            .OrderBy(ride => ride.Name)
            .ThenBy(ride => ride.Id)
            .Select(ride => new ReportRideOptionRow(
                ride.Id,
                ride.Name,
                ride.IsActive,
                ride.DeletedAt))
            .ToListAsync(cancellationToken);

    public Task<ReportRideOptionRow?> FindRideAsync(
        Guid rideId,
        CancellationToken cancellationToken) =>
        dbContext.Rides
            .IgnoreQueryFilters()
            .Where(ride => ride.Id == rideId)
            .Select(ride => new ReportRideOptionRow(
                ride.Id,
                ride.Name,
                ride.IsActive,
                ride.DeletedAt))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<int> CountDailyTicketsAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        Guid? rideId,
        CancellationToken cancellationToken)
    {
        DateTimeOffset startUtc = start.ToUniversalTime();
        DateTimeOffset endUtc = endExclusive.ToUniversalTime();
        IQueryable<Ticket> query = dbContext.Tickets
            .AsNoTracking()
            .Where(ticket =>
                ticket.Sale.SaleDate >= startUtc && ticket.Sale.SaleDate < endUtc);
        if (rideId is not null)
        {
            query = query.Where(ticket => ticket.RideId == rideId.Value);
        }

        return query.CountAsync(cancellationToken);
    }

    public async Task<ReportRevenueRow> GetRevenueAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        CancellationToken cancellationToken)
    {
        DateTimeOffset startUtc = start.ToUniversalTime();
        DateTimeOffset endUtc = endExclusive.ToUniversalTime();
        ReportRevenueRow? revenue = await dbContext.Sales
            .AsNoTracking()
            .Where(sale => sale.SaleDate >= startUtc && sale.SaleDate < endUtc)
            .GroupBy(_ => 1)
            .Select(group => new ReportRevenueRow(
                group.Sum(sale => sale.TotalAmount),
                group.Count()))
            .SingleOrDefaultAsync(cancellationToken);
        return revenue ?? new ReportRevenueRow(0m, 0);
    }
}
