using AetheriaPark.Data.Features.Rides;
using AetheriaPark.Data.Features.Sales;

namespace AetheriaPark.Data.Features.Tickets;

public interface ITicketCheckInRepository
{
    Task<List<Ride>> GetActiveAssignedRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<Ride?> FindAssignedRideAsync(
        Guid rideId,
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<List<RideSchedule>> GetSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken);

    Task<Ticket?> FindActiveTicketByCodeAsync(
        string ticketCode,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
