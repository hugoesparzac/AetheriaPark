using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideService(IRideRepository rideRepository)
{
    public async Task<Ride> CreateAsync(RideRequest request, CancellationToken cancellationToken)
    {
        Ride ride = new()
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name.Trim(),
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
