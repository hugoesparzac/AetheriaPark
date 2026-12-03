using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Employees;

namespace AetheriaPark.Data.Features.Users;

public sealed class User : AuditableEntity
{
    public Guid EmployeeId { get; init; }

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public Employee Employee { get; init; } = null!;
}
