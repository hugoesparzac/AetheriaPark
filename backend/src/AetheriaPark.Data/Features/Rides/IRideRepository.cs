namespace AetheriaPark.Data.Features.Rides;

public interface IRideRepository
{
    Task AddAsync(Ride ride, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
