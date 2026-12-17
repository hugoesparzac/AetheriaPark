namespace AetheriaPark.Business.Features.Reports;

public sealed record DailyRevenueReportResponse(
    DateOnly Date,
    decimal NetAmount,
    int SaleCount);
