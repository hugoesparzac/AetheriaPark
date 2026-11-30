using AetheriaPark.Data.Common;

namespace AetheriaPark.Data.Features.Employees;

public sealed class Employee : AuditableEntity
{
    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public string DocumentNumber { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public EmployeeRole Role { get; init; }
}
