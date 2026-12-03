namespace AetheriaPark.Business.Features.Users;

public sealed record UserCreateRequest(
    Guid EmployeeId,
    string Username,
    string Password,
    bool? IsActive);
