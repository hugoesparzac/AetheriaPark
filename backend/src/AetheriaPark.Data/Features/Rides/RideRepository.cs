using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideRepository(AetheriaParkDbContext dbContext) : IRideRepository
{
    public Task<Ride?> FindByIdAsync(Guid rideId, CancellationToken cancellationToken) =>
        dbContext.Rides.SingleOrDefaultAsync(ride => ride.Id == rideId, cancellationToken);

    public Task<Ride?> FindAssignedByIdAsync(
        Guid rideId,
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.EmployeeRides
            .Where(assignment =>
                assignment.EmployeeId == employeeId && assignment.RideId == rideId)
            .Select(assignment => assignment.Ride)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<List<Ride>> GetAllAsync(CancellationToken cancellationToken) =>
        dbContext.Rides
            .AsNoTracking()
            .OrderBy(ride => ride.Name)
            .ThenBy(ride => ride.Id)
            .ToListAsync(cancellationToken);

    public Task<List<Ride>> GetPageAsync(
        Guid? assignedEmployeeId,
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        BuildQuery(assignedEmployeeId)
            .OrderBy(ride => ride.Name)
            .ThenBy(ride => ride.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(
        Guid? assignedEmployeeId,
        CancellationToken cancellationToken) =>
        BuildQuery(assignedEmployeeId).CountAsync(cancellationToken);

    public Task<List<Ride>> GetAssignedAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.EmployeeRides
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId)
            .Select(assignment => assignment.Ride)
            .OrderBy(ride => ride.Name)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByNameAsync(
        string name,
        Guid? excludeRideId,
        CancellationToken cancellationToken)
    {
        string pattern = EscapeLikePattern(name);
        return dbContext.Rides.AnyAsync(
            ride => EF.Functions.ILike(ride.Name, pattern, "\\")
                && (excludeRideId == null || ride.Id != excludeRideId),
            cancellationToken);
    }

    public Task AddAsync(Ride ride, CancellationToken cancellationToken)
    {
        _ = dbContext.Rides.Add(ride);
        return Task.CompletedTask;
    }

    private IQueryable<Ride> BuildQuery(Guid? assignedEmployeeId) =>
        assignedEmployeeId is null
            ? dbContext.Rides.AsNoTracking()
            : dbContext.EmployeeRides
                .AsNoTracking()
                .Where(assignment => assignment.EmployeeId == assignedEmployeeId)
                .Select(assignment => assignment.Ride);

    public void Remove(Ride ride) => _ = dbContext.Rides.Remove(ride);

    public async Task ClearActiveAssignmentsAsync(
        Guid rideId,
        CancellationToken cancellationToken)
    {
        List<EmployeeRide> assignments = await dbContext.EmployeeRides
            .Where(assignment => assignment.RideId == rideId)
            .ToListAsync(cancellationToken);
        foreach (EmployeeRide assignment in assignments)
        {
            _ = dbContext.EmployeeRides.Remove(assignment);
        }
    }

    public async Task ClearActiveSchedulesAsync(
        Guid rideId,
        CancellationToken cancellationToken)
    {
        List<RideSchedule> schedules = await dbContext.RideSchedules
            .Where(schedule => schedule.RideId == rideId)
            .ToListAsync(cancellationToken);
        foreach (RideSchedule schedule in schedules)
        {
            _ = dbContext.RideSchedules.Remove(schedule);
        }
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new RideUpdateConflictException(
                "The ride was modified by another user.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_rides_name_active",
            })
        {
            throw new RideNameUniqueViolationException(
                "A ride with the same name already exists.",
                exception);
        }
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
