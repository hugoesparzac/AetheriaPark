using AetheriaPark.Data.Common;

namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeRide : AuditableEntity
{
    public Guid EmployeeId { get; init; }

    public Guid RideId { get; init; }
}
