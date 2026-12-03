namespace AetheriaPark.Data.Features.Rides;

public interface IRideScheduleRepository
{
    Task<bool> HasOverlapAsync(
        Guid rideId,
        short? dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        Guid? excludeScheduleId,
        CancellationToken cancellationToken);

    Task AddAsync(RideSchedule schedule, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
