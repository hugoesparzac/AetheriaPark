using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace AetheriaPark.Data.Features.Sales;

public sealed class SaleRepository(AetheriaParkDbContext dbContext) : ISaleRepository
{
    private const string TicketCodeSavepoint = "ux_tickets_ticket_code";

    public Task<Buyer?> FindBuyerAsync(
        Guid buyerId,
        CancellationToken cancellationToken) =>
        dbContext.Buyers
            .AsNoTracking()
            .SingleOrDefaultAsync(buyer => buyer.Id == buyerId, cancellationToken);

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

    public async Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
        Guid rideId,
        DateOnly usageDate,
        CancellationToken cancellationToken)
    {
        var counts = await dbContext.Tickets
            .Where(ticket =>
                ticket.RideId == rideId && ticket.UsageDate == usageDate)
            .GroupBy(ticket => ticket.UsageTime)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return counts.ToDictionary(entry => entry.Key, entry => entry.Count);
    }

    public async Task<Dictionary<SaleSlotKey, int>> CountActiveTicketsAsync(
        IReadOnlyCollection<SaleSlotKey> slots,
        CancellationToken cancellationToken)
    {
        if (slots.Count == 0)
        {
            return new Dictionary<SaleSlotKey, int>();
        }

        Guid[] rideIds = slots.Select(slot => slot.RideId).Distinct().ToArray();
        DateOnly[] usageDates = slots
            .Select(slot => slot.UsageDate)
            .Distinct()
            .ToArray();
        var counts = await dbContext.Tickets
            .Where(ticket =>
                rideIds.Contains(ticket.RideId)
                && usageDates.Contains(ticket.UsageDate))
            .GroupBy(ticket => new
            {
                ticket.RideId,
                ticket.UsageDate,
                ticket.UsageTime,
            })
            .Select(group => new
            {
                group.Key.RideId,
                group.Key.UsageDate,
                group.Key.UsageTime,
                Count = group.Count(),
            })
            .ToListAsync(cancellationToken);
        return counts.ToDictionary(
            entry => new SaleSlotKey(entry.RideId, entry.UsageDate, entry.UsageTime),
            entry => entry.Count);
    }

    public async Task<IRideWriteLock> LockRidesAsync(
        IReadOnlyCollection<Guid> rideIds,
        CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            if (rideIds.Count > 0)
            {
                Guid[] orderedRideIds = rideIds.Order().ToArray();
                _ = await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM rides WHERE id = ANY({orderedRideIds}) ORDER BY id FOR UPDATE",
                    cancellationToken);
            }

            return new SaleWriteLock(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task AddAsync(Sale sale, CancellationToken cancellationToken)
    {
        _ = dbContext.Sales.Add(sale);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        IDbContextTransaction? transaction = dbContext.Database.CurrentTransaction;
        if (transaction is not null)
        {
            await transaction.CreateSavepointAsync(TicketCodeSavepoint, cancellationToken);
        }

        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_tickets_ticket_code",
            })
        {
            if (transaction is not null)
            {
                await transaction.RollbackToSavepointAsync(
                    TicketCodeSavepoint,
                    cancellationToken);
            }

            throw new TicketCodeCollisionException(
                "A ticket code collided with an existing ticket.",
                exception);
        }
    }

    private sealed class SaleWriteLock(IDbContextTransaction transaction) : IRideWriteLock
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
