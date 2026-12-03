namespace AetheriaPark.Business.Features.Rides;

public sealed record RideScheduleRequest(
    short? DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotDurationMinutes,
    int SlotCapacity);
