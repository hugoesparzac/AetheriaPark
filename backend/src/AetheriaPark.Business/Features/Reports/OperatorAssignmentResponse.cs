namespace AetheriaPark.Business.Features.Reports;

public sealed record OperatorAssignmentResponse(
    Guid EmployeeId,
    string FullName,
    string DocumentNumber,
    string Email,
    int AssignedRideCount,
    IReadOnlyList<OperatorAssignedRideResponse> Rides);
