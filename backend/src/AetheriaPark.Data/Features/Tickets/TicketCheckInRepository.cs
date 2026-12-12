using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Tickets;

public sealed class TicketCheckInRepository(AetheriaParkDbContext dbContext)
    : ITicketCheckInRepository
{
    public Task<List<Ride>> GetActiveAssignedRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.EmployeeRides
            .AsNoTracking()
            .Where(assignment =>
                assignment.EmployeeId == employeeId && assignment.Ride.IsActive)
            .Select(assignment => assignment.Ride)
            .OrderBy(ride => ride.Name)
            .ThenBy(ride => ride.Id)
            .ToListAsync(cancellationToken);

    public Task<Ride?> FindAssignedRideAsync(
        Guid rideId,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.EmployeeRides
            .AsNoTracking()
            .Where(assignment =>
                assignment.EmployeeId == employeeId && assignment.RideId == rideId)
            .Select(assignment => assignment.Ride)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<List<RideSchedule>> GetSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken) =>
        dbContext.RideSchedules
            .AsNoTracking()
            .Where(schedule => schedule.RideId == rideId)
            .ToListAsync(cancellationToken);

    public async Task<Ticket?> FindActiveTicketByCodeAsync(
        string ticketCode,
        CancellationToken cancellationToken) =>
        await dbContext.Tickets
            .IgnoreQueryFilters()
            .Include(ticket => ticket.Sale)
            .ThenInclude(sale => sale.Buyer)
            .Include(ticket => ticket.Ride)
            .SingleOrDefaultAsync(
                ticket => ticket.TicketCode == ticketCode
                    && ticket.DeletedAt == null
                    && ticket.Sale.DeletedAt == null,
                cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new SaleUpdateConflictException(
                "The ticket was modified by another user.",
                exception);
        }
    }
}
