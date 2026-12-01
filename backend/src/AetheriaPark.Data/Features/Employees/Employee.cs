using AetheriaPark.Data.Common;

namespace AetheriaPark.Data.Features.Employees;

public sealed class Employee : AuditableEntity
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string DocumentNumber { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public EmployeeRole Role { get; set; }

    public ICollection<EmployeeRide> RideAssignments { get; } = [];
}
