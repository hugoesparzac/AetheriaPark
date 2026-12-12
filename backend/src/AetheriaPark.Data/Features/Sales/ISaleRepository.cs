using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Data.Features.Sales;

public interface ISaleRepository
{
    Task<Buyer?> FindBuyerAsync(Guid buyerId, CancellationToken cancellationToken);

    Task<int> CountAsync(
        Guid employeeId,
        string? search,
        CancellationToken cancellationToken);

    Task<List<SaleListRow>> GetPageAsync(
        Guid employeeId,
        string? search,
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<Sale?> FindAccessibleSaleAsync(
        Guid saleId,
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<Sale?> FindSaleForActionReadAsync(
        Guid saleId,
        CancellationToken cancellationToken);

    Task<Sale?> FindSaleForActionAsync(
        Guid saleId,
        CancellationToken cancellationToken);

    Task<HashSet<Guid>> GetAssignedRideIdsAsync(
        Guid employeeId,
        IReadOnlyCollection<Guid> rideIds,
        CancellationToken cancellationToken);

    Task<bool> SaleExistsAsync(Guid saleId, CancellationToken cancellationToken);

    Task<List<Ride>> GetActiveAssignedRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<Ride?> FindAssignedRideAsync(
        Guid rideId,
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<List<RideSchedule>> GetSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken);

    Task<Dictionary<TimeOnly, int>> GetSlotTicketCountsAsync(
        Guid rideId,
        DateOnly usageDate,
        CancellationToken cancellationToken);

    Task<Dictionary<SaleSlotKey, int>> CountActiveTicketsAsync(
        IReadOnlyCollection<SaleSlotKey> slots,
        CancellationToken cancellationToken);

    Task<IRideWriteLock> LockRidesAsync(
        IReadOnlyCollection<Guid> rideIds,
        CancellationToken cancellationToken);

    Task AddAsync(Sale sale, CancellationToken cancellationToken);

    void RemoveTicket(Ticket ticket);

    void RemoveSale(Sale sale);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
