namespace AetheriaPark.Data.Features.Reports;

public sealed record ReportTopRideRow(
    Guid RideId,
    string Name,
    int TicketCount,
    decimal NetAmount,
    bool IsActive,
    DateTimeOffset? DeletedAt);
