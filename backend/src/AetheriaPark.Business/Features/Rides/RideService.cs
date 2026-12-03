using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideService(IRideRepository rideRepository)
{
    public async Task<List<RideResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        List<Ride> rides = await rideRepository.GetAllAsync(cancellationToken);
        return rides.Select(ToResponse).ToList();
    }

    public async Task<List<RideResponse>> GetAllAsync(
        string role,
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        List<Ride> rides = string.Equals(role, "Admin", StringComparison.Ordinal)
            ? await rideRepository.GetAllAsync(cancellationToken)
            : await rideRepository.GetAssignedAsync(actorEmployeeId, cancellationToken);
        return rides.Select(ToResponse).ToList();
    }

    public async Task<RideResponse> CreateAsync(
        RideRequest request,
        CancellationToken cancellationToken)
    {
        string name = request.Name.Trim();
        bool nameExists = await rideRepository.ExistsByNameAsync(
            name,
            null,
            cancellationToken);
        if (nameExists)
        {
            throw new RideNameConflictException("Ya existe una atracción con ese nombre.");
        }

        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Description = NormalizeDescription(request.Description),
            TicketPrice = request.TicketPrice,
            IsActive = request.IsActive,
        };

        await rideRepository.AddAsync(ride, cancellationToken);
        await SaveChangesAsync(cancellationToken);

        return ToResponse(ride);
    }

    public async Task<RideResponse> GetByIdAsync(
        Guid rideId,
        string role,
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        Ride ride = await FindVisibleAsync(
            rideId,
            role,
            actorEmployeeId,
            cancellationToken);

        return ToResponse(ride);
    }

    public async Task<RideResponse> UpdateAsync(
        Guid rideId,
        string role,
        Guid actorEmployeeId,
        RideRequest request,
        CancellationToken cancellationToken)
    {
        Ride ride = await FindVisibleAsync(
            rideId,
            role,
            actorEmployeeId,
            cancellationToken);
        string name = request.Name.Trim();
        bool nameExists = await rideRepository.ExistsByNameAsync(
            name,
            ride.Id,
            cancellationToken);
        if (nameExists)
        {
            throw new RideNameConflictException("Ya existe una atracción con ese nombre.");
        }

        ride.Name = name;
        ride.Description = NormalizeDescription(request.Description);
        ride.TicketPrice = request.TicketPrice;
        ride.IsActive = request.IsActive;

        await SaveChangesAsync(cancellationToken);

        return ToResponse(ride);
    }

    public async Task DeleteAsync(Guid rideId, CancellationToken cancellationToken)
    {
        Ride ride = await rideRepository.FindByIdAsync(rideId, cancellationToken)
            ?? throw new RideNotFoundException("La atracción no existe.");

        await rideRepository.ClearActiveAssignmentsAsync(ride.Id, cancellationToken);
        await rideRepository.ClearActiveSchedulesAsync(ride.Id, cancellationToken);
        rideRepository.Remove(ride);
        await SaveChangesAsync(cancellationToken);
    }

    private async Task<Ride> FindVisibleAsync(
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

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await rideRepository.SaveChangesAsync(cancellationToken);
        }
        catch (RideNameUniqueViolationException exception)
        {
            throw new RideNameConflictException(
                "Ya existe una atracción con ese nombre.",
                exception);
        }
        catch (RideUpdateConflictException exception)
        {
            throw new RideConcurrencyConflictException(
                "La atracción fue modificada por otro usuario. Recarga e intenta nuevamente.",
                exception);
        }
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static RideResponse ToResponse(Ride ride) =>
        new(ride.Id, ride.Name, ride.Description, ride.TicketPrice, ride.IsActive);
}
