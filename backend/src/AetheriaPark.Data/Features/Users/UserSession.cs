using AetheriaPark.Data.Features.Employees;

namespace AetheriaPark.Data.Features.Users;

public sealed record UserSession(
    Guid UserId,
    Guid EmployeeId,
    string EmployeeName,
    EmployeeRole Role);
