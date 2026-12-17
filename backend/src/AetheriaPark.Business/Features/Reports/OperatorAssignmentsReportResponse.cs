namespace AetheriaPark.Business.Features.Reports;

public sealed record OperatorAssignmentsReportResponse(
    int TotalOperators,
    int UnassignedOperators,
    IReadOnlyList<OperatorAssignmentResponse> Operators);
