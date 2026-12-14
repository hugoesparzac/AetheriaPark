namespace AetheriaPark.Data.Features.Reports;

public sealed record ReportRideOptionRow(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset? DeletedAt);
