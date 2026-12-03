using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideScheduleRepository(AetheriaParkDbContext dbContext)
    : IRideScheduleRepository
{
    public Task<bool> HasOverlapAsync(
        Guid rideId,
        short? dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        Guid? excludeScheduleId,
        CancellationToken cancellationToken) =>
        dbContext.RideSchedules.AnyAsync(
            schedule =>
                schedule.RideId == rideId
                && (schedule.DayOfWeek == null
                    || dayOfWeek == null
                    || schedule.DayOfWeek == dayOfWeek)
                && schedule.StartTime < endTime
                && schedule.EndTime > startTime
                && (excludeScheduleId == null || schedule.Id != excludeScheduleId),
            cancellationToken);

    public Task AddAsync(RideSchedule schedule, CancellationToken cancellationToken)
    {
        _ = dbContext.RideSchedules.Add(schedule);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
