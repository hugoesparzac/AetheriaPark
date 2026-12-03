namespace AetheriaPark.Data.Features.Rides;

public interface IRideScheduleRepository
{
    Task<List<RideSchedule>> GetActiveSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken);

    Task<RideSchedule?> FindByIdAsync(
        Guid scheduleId,
        Guid rideId,
        CancellationToken cancellationToken);

    Task<IRideWriteLock> LockRideAsync(Guid rideId, CancellationToken cancellationToken);

    Task AddAsync(RideSchedule schedule, CancellationToken cancellationToken);

    void Remove(RideSchedule schedule);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
