using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeRide : AuditableEntity
{
    public Guid EmployeeId { get; init; }

    public Guid RideId { get; init; }

    public Employee Employee { get; init; } = null!;

    public Ride Ride { get; init; } = null!;
}
