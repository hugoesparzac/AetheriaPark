namespace AetheriaPark.API.Features.Auth;

public sealed record LoginResponse(string Token, string EmployeeName, string Role);
