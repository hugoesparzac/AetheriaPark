using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideRepository(AetheriaParkDbContext dbContext) : IRideRepository
{
    public Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken) =>
        dbContext.Rides.SingleOrDefaultAsync(ride => ride.Id == rideId, cancellationToken);

    public Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken) =>
        dbContext.Rides
            .AsNoTracking()
            .OrderBy(ride => ride.Name)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByNameAsync(
        string name,
        Guid? excludeRideId,
        CancellationToken cancellationToken)
    {
        string pattern = EscapeLikePattern(name);
        return dbContext.Rides.AnyAsync(
            ride => EF.Functions.ILike(ride.Name, pattern, "\\")
                && (excludeRideId == null || ride.Id != excludeRideId),
            cancellationToken);
    }

    public Task AddAsync(Ride ride, CancellationToken cancellationToken)
    {
        _ = dbContext.Rides.Add(ride);
        return Task.CompletedTask;
    }

    public void Remove(Ride ride) => _ = dbContext.Rides.Remove(ride);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
