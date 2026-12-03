using AetheriaPark.Data.Features.Employees;

namespace AetheriaPark.Business.Features.Auth;

public sealed record AuthenticatedUser(
    Guid EmployeeId,
    string EmployeeName,
    EmployeeRole Role,
    Guid UserId);
