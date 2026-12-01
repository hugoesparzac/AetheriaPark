using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideService(IRideRepository rideRepository)
{
    public async Task<List<RideResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        List<Ride> rides = await rideRepository.GetAllAsync(cancellationToken);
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
        await rideRepository.SaveChangesAsync(cancellationToken);

        return ToResponse(ride);
    }

    public async Task<RideResponse> GetByIdAsync(
        Guid rideId,
        CancellationToken cancellationToken)
    {
        Ride ride = await rideRepository.FindByIdAsync(rideId, cancellationToken)
            ?? throw new RideNotFoundException("La atracción no existe.");

        return ToResponse(ride);
    }

    public async Task<RideResponse> UpdateAsync(
        Guid rideId,
        RideRequest request,
        CancellationToken cancellationToken)
    {
        Ride ride = await rideRepository.FindByIdAsync(rideId, cancellationToken)
            ?? throw new RideNotFoundException("La atracción no existe.");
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

        await rideRepository.SaveChangesAsync(cancellationToken);

        return ToResponse(ride);
    }

    public async Task DeleteAsync(Guid rideId, CancellationToken cancellationToken)
    {
        Ride ride = await rideRepository.FindByIdAsync(rideId, cancellationToken)
            ?? throw new RideNotFoundException("La atracción no existe.");

        rideRepository.Remove(ride);
        await rideRepository.SaveChangesAsync(cancellationToken);
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static RideResponse ToResponse(Ride ride) =>
        new(ride.Id, ride.Name, ride.Description, ride.TicketPrice, ride.IsActive);
}
