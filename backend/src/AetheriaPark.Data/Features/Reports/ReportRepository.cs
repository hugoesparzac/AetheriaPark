using AetheriaPark.Data.Features.Employees;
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

    public Task<List<ReportOperatorRow>> GetOperatorAssignmentsAsync(
        CancellationToken cancellationToken) =>
        dbContext.Employees
            .AsNoTracking()
            .AsSplitQuery()
            .Where(employee => employee.Role == EmployeeRole.RideOperator)
            .OrderBy(employee => employee.LastName)
            .ThenBy(employee => employee.FirstName)
            .ThenBy(employee => employee.Id)
            .Select(employee => new ReportOperatorRow(
                employee.Id,
                employee.FirstName,
                employee.LastName,
                employee.DocumentNumber,
                employee.Email,
                employee.RideAssignments
                    .OrderBy(assignment => assignment.Ride.Name)
                    .ThenBy(assignment => assignment.Ride.Id)
                    .Select(assignment => new ReportOperatorRideRow(
                        assignment.RideId,
                        assignment.Ride.Name,
                        assignment.Ride.IsActive))
                    .ToList()))
            .ToListAsync(cancellationToken);

    public async Task<ReportTopBuyerRow?> GetTopBuyerAsync(
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        CancellationToken cancellationToken)
    {
        DateTimeOffset startUtc = start.ToUniversalTime();
        DateTimeOffset endUtc = endExclusive.ToUniversalTime();
        return await dbContext.Tickets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ticket =>
                ticket.DeletedAt == null
                && ticket.Sale.DeletedAt == null
                && ticket.Sale.SaleDate >= startUtc
                && ticket.Sale.SaleDate < endUtc)
            .GroupBy(ticket => new
            {
                ticket.Sale.BuyerId,
                ticket.Sale.Buyer.FirstName,
                ticket.Sale.Buyer.LastName,
                ticket.Sale.Buyer.DocumentNumber,
                ticket.Sale.Buyer.DeletedAt,
            })
            .OrderByDescending(group => group.Count())
            .ThenByDescending(group => group.Sum(ticket => ticket.UnitPrice))
            .ThenBy(group => group.Key.LastName)
            .ThenBy(group => group.Key.FirstName)
            .ThenBy(group => group.Key.BuyerId)
            .Select(group => new ReportTopBuyerRow(
                group.Key.BuyerId,
                group.Key.FirstName,
                group.Key.LastName,
                group.Key.DocumentNumber,
                group.Count(),
                group.Sum(ticket => ticket.UnitPrice),
                group.Key.DeletedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ReportTopRideRow?> GetTopSellingRideAsync(
        DateTimeOffset cutoff,
        CancellationToken cancellationToken)
    {
        DateTimeOffset cutoffUtc = cutoff.ToUniversalTime();
        return await dbContext.Tickets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ticket =>
                ticket.DeletedAt == null
                && ticket.Sale.DeletedAt == null
                && ticket.Sale.SaleDate <= cutoffUtc)
            .GroupBy(ticket => new
            {
                ticket.RideId,
                ticket.Ride.Name,
                ticket.Ride.IsActive,
                ticket.Ride.DeletedAt,
            })
            .OrderByDescending(group => group.Count())
            .ThenByDescending(group => group.Sum(ticket => ticket.UnitPrice))
            .ThenBy(group => group.Key.Name)
            .ThenBy(group => group.Key.RideId)
            .Select(group => new ReportTopRideRow(
                group.Key.RideId,
                group.Key.Name,
                group.Count(),
                group.Sum(ticket => ticket.UnitPrice),
                group.Key.IsActive,
                group.Key.DeletedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
