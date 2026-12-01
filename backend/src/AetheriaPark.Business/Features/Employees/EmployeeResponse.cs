namespace AetheriaPark.Business.Features.Employees;

public sealed record EmployeeResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string DocumentNumber,
    string Email,
    string? Phone,
    string Role,
    IReadOnlyList<EmployeeRideResponse> AssignedRides);
