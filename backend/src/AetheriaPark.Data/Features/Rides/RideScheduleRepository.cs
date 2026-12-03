using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideScheduleRepository(AetheriaParkDbContext dbContext)
    : IRideScheduleRepository
{
    public Task<List<RideSchedule>> GetActiveSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken) =>
        dbContext.RideSchedules
            .AsNoTracking()
            .Where(schedule => schedule.RideId == rideId)
            .ToListAsync(cancellationToken);

    public Task<RideSchedule?> FindByIdAsync(
        Guid scheduleId,
        Guid rideId,
        CancellationToken cancellationToken) =>
        dbContext.RideSchedules.SingleOrDefaultAsync(
            schedule => schedule.Id == scheduleId && schedule.RideId == rideId,
            cancellationToken);

    public Task AddAsync(RideSchedule schedule, CancellationToken cancellationToken)
    {
        _ = dbContext.RideSchedules.Add(schedule);
        return Task.CompletedTask;
    }

    public void Remove(RideSchedule schedule) =>
        _ = dbContext.RideSchedules.Remove(schedule);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
