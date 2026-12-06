using AetheriaPark.Business.Common;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideService(IRideRepository rideRepository)
{
    public async Task<PagedResult<RideResponse>> GetPageAsync(
        string role,
        Guid actorEmployeeId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        Guid? assignedEmployeeId = string.Equals(role, "Admin", StringComparison.Ordinal)
            ? null
            : actorEmployeeId;
        int totalCount = await rideRepository.CountAsync(
            assignedEmployeeId,
            cancellationToken);
        List<Ride> rides = await rideRepository.GetPageAsync(
            assignedEmployeeId,
            PageRequest.GetSkip(page, pageSize),
            pageSize,
            cancellationToken);
        var items = rides.Select(ToResponse).ToList();
        return new PagedResult<RideResponse>(items, page, pageSize, totalCount);
    }

    public async Task<List<RideOptionResponse>> GetOptionsAsync(
        CancellationToken cancellationToken)
    {
        List<Ride> rides = await rideRepository.GetAllAsync(cancellationToken);
        return rides.Select(ride => new RideOptionResponse(ride.Id, ride.Name, ride.IsActive)).ToList();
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
        Ride ride = await RideAccessPolicy.EnsureVisibleAsync(
            rideRepository,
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
        Ride ride = await RideAccessPolicy.EnsureVisibleAsync(
            rideRepository,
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
