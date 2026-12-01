using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideService(IRideRepository rideRepository)
{
    public async Task<Ride> CreateAsync(RideRequest request, CancellationToken cancellationToken)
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
            Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim(),
            TicketPrice = request.TicketPrice,
            IsActive = request.IsActive,
        };

        await rideRepository.AddAsync(ride, cancellationToken);
        await rideRepository.SaveChangesAsync(cancellationToken);

        return ride;
    }
}
