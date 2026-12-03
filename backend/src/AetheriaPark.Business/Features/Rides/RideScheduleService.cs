using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleService(
    IRideRepository rideRepository,
    IRideScheduleRepository scheduleRepository)
{
    public async Task<RideScheduleResponse> AddAsync(
        Guid rideId,
        string role,
        Guid actorEmployeeId,
        RideScheduleRequest request,
        CancellationToken cancellationToken)
    {
        _ = await RideAccessPolicy.EnsureVisibleAsync(
            rideRepository,
            rideId,
            role,
            actorEmployeeId,
            cancellationToken);

        await using IRideWriteLock writeLock = await scheduleRepository.LockRideAsync(
            rideId,
            cancellationToken);
        List<RideSchedule> schedules = await scheduleRepository.GetActiveSchedulesAsync(
            rideId,
            cancellationToken);
        if (schedules.Any(schedule => Overlaps(schedule, request)))
        {
            throw new RideScheduleOverlapException(
                "La franja se superpone con otro horario activo de la atracción.");
        }

        RideSchedule schedule = new()
        {
            Id = Guid.CreateVersion7(),
            RideId = rideId,
            DayOfWeek = request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            SlotDurationMinutes = request.SlotDurationMinutes,
            SlotCapacity = request.SlotCapacity,
        };

        await scheduleRepository.AddAsync(schedule, cancellationToken);
        await SaveChangesAsync(cancellationToken);
        await writeLock.CommitAsync(cancellationToken);

        return ToResponse(schedule);
    }

    public async Task<List<RideScheduleResponse>> GetByRideAsync(
        Guid rideId,
        string role,
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        _ = await RideAccessPolicy.EnsureVisibleAsync(
            rideRepository,
            rideId,
            role,
            actorEmployeeId,
            cancellationToken);

        List<RideSchedule> schedules = await scheduleRepository.GetActiveSchedulesAsync(
            rideId,
            cancellationToken);
        return schedules
            .OrderBy(schedule => schedule.DayOfWeek)
            .ThenBy(schedule => schedule.StartTime)
            .Select(ToResponse)
            .ToList();
    }

    public async Task<RideScheduleResponse> UpdateAsync(
        Guid rideId,
        Guid scheduleId,
        string role,
        Guid actorEmployeeId,
        RideScheduleRequest request,
        CancellationToken cancellationToken)
    {
        _ = await RideAccessPolicy.EnsureVisibleAsync(
            rideRepository,
            rideId,
            role,
            actorEmployeeId,
            cancellationToken);

        await using IRideWriteLock writeLock = await scheduleRepository.LockRideAsync(
            rideId,
            cancellationToken);
        RideSchedule schedule = await scheduleRepository.FindByIdAsync(
            scheduleId,
            rideId,
            cancellationToken)
            ?? throw new RideScheduleNotFoundException("La franja no existe.");

        List<RideSchedule> schedules = await scheduleRepository.GetActiveSchedulesAsync(
            rideId,
            cancellationToken);
        if (schedules.Any(existing =>
            existing.Id != schedule.Id && Overlaps(existing, request)))
        {
            throw new RideScheduleOverlapException(
                "La franja se superpone con otro horario activo de la atracción.");
        }

        schedule.DayOfWeek = request.DayOfWeek;
        schedule.StartTime = request.StartTime;
        schedule.EndTime = request.EndTime;
        schedule.SlotDurationMinutes = request.SlotDurationMinutes;
        schedule.SlotCapacity = request.SlotCapacity;

        await SaveChangesAsync(cancellationToken);
        await writeLock.CommitAsync(cancellationToken);

        return ToResponse(schedule);
    }

    public async Task RemoveAsync(
        Guid rideId,
        Guid scheduleId,
        string role,
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        _ = await RideAccessPolicy.EnsureVisibleAsync(
            rideRepository,
            rideId,
            role,
            actorEmployeeId,
            cancellationToken);

        await using IRideWriteLock writeLock = await scheduleRepository.LockRideAsync(
            rideId,
            cancellationToken);
        RideSchedule schedule = await scheduleRepository.FindByIdAsync(
            scheduleId,
            rideId,
            cancellationToken)
            ?? throw new RideScheduleNotFoundException("La franja no existe.");

        scheduleRepository.Remove(schedule);
        await SaveChangesAsync(cancellationToken);
        await writeLock.CommitAsync(cancellationToken);
    }

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await scheduleRepository.SaveChangesAsync(cancellationToken);
        }
        catch (RideScheduleUpdateConflictException exception)
        {
            throw new RideScheduleConcurrencyConflictException(
                "El horario fue modificado por otro usuario. Recarga e intenta nuevamente.",
                exception);
        }
    }

    private static bool Overlaps(RideSchedule existing, RideScheduleRequest request) =>
        (existing.DayOfWeek == null
            || request.DayOfWeek == null
            || existing.DayOfWeek == request.DayOfWeek)
        && existing.StartTime < request.EndTime
        && existing.EndTime > request.StartTime;

    private static RideScheduleResponse ToResponse(RideSchedule schedule) =>
        new(
            schedule.Id,
            schedule.RideId,
            schedule.DayOfWeek,
            schedule.StartTime,
            schedule.EndTime,
            schedule.SlotDurationMinutes,
            schedule.SlotCapacity);
}
