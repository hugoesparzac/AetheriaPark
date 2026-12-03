using AetheriaPark.Data.Common;

namespace AetheriaPark.Data.Features.Rides;

public sealed class RideSchedule : AuditableEntity
{
    public Guid RideId { get; init; }

    public Ride Ride { get; init; } = null!;

    public short? DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public int SlotDurationMinutes { get; set; }

    public int SlotCapacity { get; set; }
}
