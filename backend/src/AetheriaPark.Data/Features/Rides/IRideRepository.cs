namespace AetheriaPark.Data.Features.Rides;

public interface IRideRepository
{
    Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken);

    Task<Ride?> FindAssignedByIdAsync(
        Guid rideId,
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken);

    Task<List<Ride>> GetPageAsync(
        Guid? assignedEmployeeId,
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<int> CountAsync(
        Guid? assignedEmployeeId,
        CancellationToken cancellationToken);

    Task<List<Ride>> GetAssignedAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<bool> ExistsByNameAsync(
        string name,
        Guid? excludeRideId,
        CancellationToken cancellationToken);

    Task AddAsync(Ride ride, CancellationToken cancellationToken);

    Task ClearActiveAssignmentsAsync(Guid rideId, CancellationToken cancellationToken);

    Task ClearActiveSchedulesAsync(Guid rideId, CancellationToken cancellationToken);

    void Remove(Ride ride);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
