using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;

namespace AetheriaPark.UnitTests.Features.Sales;

internal sealed class SaleActionFakeRepository : ISaleRepository
{
    public Sale? Sale { get; set; }

    public Sale? LockedSale { get; set; }

    public bool ThrowSaveConflict { get; set; }

    public Dictionary<Guid, Ride> AssignedRides { get; } = [];

    public List<RideSchedule> Schedules { get; set; } = [];

    public Dictionary<SaleSlotKey, int> ExistingTicketCounts { get; } = [];

    public List<Ticket> RemovedTickets { get; } = [];

    public List<Sale> RemovedSales { get; } = [];

    public int LockCalls { get; private set; }

    public IReadOnlyList<Guid> LockedRideIds { get; private set; } = [];

    public int SaveCalls { get; private set; }

    public int CountCalls { get; private set; }

    public IReadOnlyCollection<SaleSlotKey> LastRequestedSlots { get; private set; } = [];

    public Guid? LastRequestedScheduleRideId { get; private set; }

    public int CommitCalls { get; private set; }

    public int SaveCallsAtCommit { get; private set; }

    public Task<Sale?> FindSaleForActionReadAsync(
        Guid saleId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Sale);

    public Task<Sale?> FindSaleForActionAsync(
        Guid saleId,
        CancellationToken cancellationToken) =>
        Task.FromResult(LockedSale ?? Sale);

    public Task<HashSet<Guid>> GetAssignedRideIdsAsync(
        Guid employeeId,
        IReadOnlyCollection<Guid> rideIds,
        CancellationToken cancellationToken) =>
        Task.FromResult(
            AssignedRides.Keys.Intersect(rideIds).ToHashSet());

    public Task<Sale?> FindAccessibleSaleAsync(
        Guid saleId,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        Task.FromResult<Sale?>(null);

    public Task<bool> SaleExistsAsync(Guid saleId, CancellationToken cancellationToken) =>
        Task.FromResult(Sale is not null);

    public Task<Buyer?> FindBuyerAsync(
        Guid buyerId,
        CancellationToken cancellationToken) =>
        Task.FromResult<Buyer?>(null);

    public Task<int> CountAsync(
        Guid employeeId,
        string? search,
        CancellationToken cancellationToken) =>
        Task.FromResult(0);

    public Task<List<SaleListRow>> GetPageAsync(
        Guid employeeId,
        string? search,
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        Task.FromResult<List<SaleListRow>>([]);

    public Task<List<Ride>> GetActiveAssignedRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        Task.FromResult(
            AssignedRides.Values
                .Where(ride => ride.IsActive)
                .OrderBy(ride => ride.Name)
                .ThenBy(ride => ride.Id)
                .ToList());

    public Task<Ride?> FindAssignedRideAsync(
        Guid rideId,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        Task.FromResult(AssignedRides.GetValueOrDefault(rideId));

    public Task<List<RideSchedule>> GetSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken)
    {
        LastRequestedScheduleRideId = rideId;
        return Task.FromResult(
            Schedules.Where(schedule => schedule.RideId == rideId).ToList());
    }

    public Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
        Guid rideId,
        DateOnly usageDate,
        CancellationToken cancellationToken) =>
        Task.FromResult(new Dictionary<TimeOnly, int>());

    public Task<Dictionary<SaleSlotKey, int>> CountActiveTicketsAsync(
        IReadOnlyCollection<SaleSlotKey> slots,
        CancellationToken cancellationToken)
    {
        CountCalls++;
        LastRequestedSlots = slots;
        Dictionary<SaleSlotKey, int> counts = [];
        foreach (SaleSlotKey slot in slots)
        {
            counts[slot] = ExistingTicketCounts.GetValueOrDefault(slot);
        }

        return Task.FromResult(counts);
    }

    public Task<IRideWriteLock> LockRidesAsync(
        IReadOnlyCollection<Guid> rideIds,
        CancellationToken cancellationToken)
    {
        LockCalls++;
        LockedRideIds = rideIds.ToList();
        return Task.FromResult<IRideWriteLock>(new FakeRideWriteLock(this));
    }

    public Task AddAsync(Sale sale, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public void RemoveTicket(Ticket ticket) => RemovedTickets.Add(ticket);

    public void RemoveSale(Sale sale) => RemovedSales.Add(sale);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        SaveCalls++;
        if (ThrowSaveConflict)
        {
            throw new SaleUpdateConflictException("The sale was modified by another user.");
        }

        return Task.CompletedTask;
    }

    private sealed class FakeRideWriteLock(SaleActionFakeRepository repository) : IRideWriteLock
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            repository.CommitCalls++;
            repository.SaveCallsAtCommit = repository.SaveCalls;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
