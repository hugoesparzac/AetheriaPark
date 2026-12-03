using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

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

    public async Task<IRideWriteLock> LockRideAsync(
        Guid rideId,
        CancellationToken cancellationToken)
    {
        IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        try
        {
            _ = await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM rides WHERE id = {rideId} FOR UPDATE",
                cancellationToken);
            return new RideWriteLock(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task AddAsync(RideSchedule schedule, CancellationToken cancellationToken)
    {
        _ = dbContext.RideSchedules.Add(schedule);
        return Task.CompletedTask;
    }

    public void Remove(RideSchedule schedule) =>
        _ = dbContext.RideSchedules.Remove(schedule);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new RideScheduleUpdateConflictException(
                "The ride schedule was modified by another user.",
                exception);
        }
    }

    private sealed class RideWriteLock(IDbContextTransaction transaction) : IRideWriteLock
    {
        public Task CommitAsync(CancellationToken cancellationToken) =>
            transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
