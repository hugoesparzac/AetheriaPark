namespace AetheriaPark.Business.Features.Employees;

public sealed record EmployeeRequest(
    string FirstName,
    string LastName,
    string DocumentNumber,
    string Email,
    string? Phone,
    string Role,
    IReadOnlyList<Guid>? RideIds = null);
