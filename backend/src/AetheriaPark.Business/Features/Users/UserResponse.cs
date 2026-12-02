namespace AetheriaPark.Business.Features.Users;

public sealed record UserResponse(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string Role,
    string Username,
    bool IsActive,
    DateTimeOffset? LastLoginAt);
