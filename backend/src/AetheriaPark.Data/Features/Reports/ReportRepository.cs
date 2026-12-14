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
}
