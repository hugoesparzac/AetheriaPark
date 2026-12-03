namespace AetheriaPark.Business.Features.Users;

public sealed record UserUpdateRequest(
    string Username,
    string? Password,
    bool? IsActive);
