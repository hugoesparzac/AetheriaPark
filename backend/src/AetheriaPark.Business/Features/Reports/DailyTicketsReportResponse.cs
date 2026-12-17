namespace AetheriaPark.Business.Features.Reports;

public sealed record DailyTicketsReportResponse(
    DateOnly Date,
    Guid? RideId,
    string? RideName,
    int Count);
