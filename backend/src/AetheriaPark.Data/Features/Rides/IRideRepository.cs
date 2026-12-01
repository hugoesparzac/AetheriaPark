namespace AetheriaPark.Data.Features.Rides;

public interface IRideRepository
{
    Task<bool> ExistsByNameAsync(
        string name,
        Guid? excludeRideId,
        CancellationToken cancellationToken);

    Task AddAsync(Ride ride, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
