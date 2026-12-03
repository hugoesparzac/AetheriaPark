namespace AetheriaPark.Business.Features.Rides;

public sealed record RideScheduleResponse(
    Guid Id,
    Guid RideId,
    short? DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotDurationMinutes,
    int SlotCapacity);
