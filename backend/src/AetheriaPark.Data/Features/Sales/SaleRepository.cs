using AetheriaPark.Data.Common;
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

    public Task<int> CountAsync(
        Guid employeeId,
        string? search,
        CancellationToken cancellationToken) =>
        BuildVisibleSalesQuery(employeeId, search).CountAsync(cancellationToken);

    public Task<List<SaleListRow>> GetPageAsync(
        Guid employeeId,
        string? search,
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        BuildVisibleSalesQuery(employeeId, search)
            .OrderByDescending(sale => sale.SaleDate)
            .ThenByDescending(sale => sale.Id)
            .Skip(skip)
            .Take(take)
            .Select(sale => new SaleListRow(
                sale.Id,
                sale.Buyer.FirstName,
                sale.Buyer.LastName,
                sale.Buyer.DocumentNumber,
                sale.SaleDate,
                sale.TotalAmount,
                sale.Tickets.Count(ticket => ticket.DeletedAt == null)))
            .ToListAsync(cancellationToken);

    public Task<Sale?> FindAccessibleSaleAsync(
        Guid saleId,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.Sales
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(sale =>
                sale.DeletedAt == null
                && sale.Id == saleId
                && (sale.EmployeeId == employeeId
                    || sale.Tickets.Any(ticket =>
                        ticket.DeletedAt == null
                        && dbContext.EmployeeRides.Any(assignment =>
                            assignment.EmployeeId == employeeId
                            && assignment.RideId == ticket.RideId
                            && assignment.DeletedAt == null))))
            .Include(sale => sale.Buyer)
            .Include(sale => sale.Employee)
            .Include(sale => sale.Tickets.Where(ticket => ticket.DeletedAt == null))
            .ThenInclude(ticket => ticket.Ride)
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Sale?> FindSaleForActionReadAsync(
        Guid saleId,
        CancellationToken cancellationToken) =>
        BuildSaleForActionQuery()
            .AsNoTracking()
            .SingleOrDefaultAsync(sale => sale.Id == saleId, cancellationToken);

    public Task<Sale?> FindSaleForActionAsync(
        Guid saleId,
        CancellationToken cancellationToken) =>
        BuildSaleForActionQuery()
            .SingleOrDefaultAsync(sale => sale.Id == saleId, cancellationToken);

    public async Task<HashSet<Guid>> GetAssignedRideIdsAsync(
        Guid employeeId,
        IReadOnlyCollection<Guid> rideIds,
        CancellationToken cancellationToken)
    {
        if (rideIds.Count == 0)
        {
            return [];
        }

        Guid[] requestedRideIds = rideIds.Distinct().ToArray();
        List<Guid> assignedRideIds = await dbContext.EmployeeRides
            .AsNoTracking()
            .Where(assignment =>
                assignment.EmployeeId == employeeId
                && requestedRideIds.Contains(assignment.RideId))
            .Select(assignment => assignment.RideId)
            .ToListAsync(cancellationToken);
        return assignedRideIds.ToHashSet();
    }

    public Task<bool> SaleExistsAsync(Guid saleId, CancellationToken cancellationToken) =>
        dbContext.Sales
            .IgnoreQueryFilters()
            .AnyAsync(sale => sale.Id == saleId && sale.DeletedAt == null, cancellationToken);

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

    public void RemoveTicket(Ticket ticket) =>
        _ = dbContext.Tickets.Remove(ticket);

    public void RemoveSale(Sale sale) =>
        _ = dbContext.Sales.Remove(sale);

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
        catch (DbUpdateConcurrencyException exception)
        {
            throw new SaleUpdateConflictException(
                "The sale was modified by another user.",
                exception);
        }
    }

    private IQueryable<Sale> BuildSaleForActionQuery() =>
        dbContext.Sales
            .IgnoreQueryFilters()
            .Where(sale => sale.DeletedAt == null)
            .Include(sale => sale.Buyer)
            .Include(sale => sale.Employee)
            .Include(sale => sale.Tickets.Where(ticket => ticket.DeletedAt == null))
            .ThenInclude(ticket => ticket.Ride)
            .AsSplitQuery();

    private IQueryable<Sale> BuildVisibleSalesQuery(Guid employeeId, string? search)
    {
        IQueryable<Sale> query = dbContext.Sales
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(sale =>
                sale.DeletedAt == null
                && (sale.EmployeeId == employeeId
                    || sale.Tickets.Any(ticket =>
                        ticket.DeletedAt == null
                        && dbContext.EmployeeRides.Any(assignment =>
                            assignment.EmployeeId == employeeId
                            && assignment.RideId == ticket.RideId
                            && assignment.DeletedAt == null))));
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = LikePattern.Contains(search);
            query = query.Where(sale =>
                EF.Functions.ILike(sale.Buyer.FirstName, pattern, "\\")
                || EF.Functions.ILike(sale.Buyer.LastName, pattern, "\\")
                || EF.Functions.ILike(
                    sale.Buyer.FirstName + " " + sale.Buyer.LastName,
                    pattern,
                    "\\")
                || EF.Functions.ILike(sale.Buyer.DocumentNumber, pattern, "\\")
                || sale.Tickets.Any(ticket =>
                    ticket.DeletedAt == null
                    && EF.Functions.ILike(ticket.TicketCode, pattern, "\\")));
        }

        return query;
    }

    private sealed class SaleWriteLock(IDbContextTransaction transaction) : IRideWriteLock
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
