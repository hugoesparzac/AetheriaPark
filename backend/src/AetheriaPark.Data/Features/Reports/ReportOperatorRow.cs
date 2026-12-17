namespace AetheriaPark.Data.Features.Reports;

public sealed record ReportOperatorRow(
    Guid EmployeeId,
    string FirstName,
    string LastName,
    string DocumentNumber,
    string Email,
    IReadOnlyList<ReportOperatorRideRow> Rides);
