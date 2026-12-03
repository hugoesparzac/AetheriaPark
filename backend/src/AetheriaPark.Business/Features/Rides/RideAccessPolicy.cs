using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

internal static class RideAccessPolicy
{
    public static async Task<Ride> EnsureVisibleAsync(
        IRideRepository rideRepository,
        Guid rideId,
        string role,
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        bool isAdmin = string.Equals(role, "Admin", StringComparison.Ordinal);
        Ride? ride = isAdmin
            ? await rideRepository.FindByIdAsync(rideId, cancellationToken)
            : await rideRepository.FindAssignedByIdAsync(
                rideId,
                actorEmployeeId,
                cancellationToken);
        if (ride is not null)
        {
            return ride;
        }

        if (!isAdmin)
        {
            throw new RideAccessDeniedException("No tienes acceso a esta atracción.");
        }

        throw new RideNotFoundException("La atracción no existe.");
    }
}
