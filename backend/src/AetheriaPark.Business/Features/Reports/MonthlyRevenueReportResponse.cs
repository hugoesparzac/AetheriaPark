namespace AetheriaPark.Business.Features.Reports;

public sealed record MonthlyRevenueReportResponse(
    int Month,
    int Year,
    decimal NetAmount,
    int SaleCount);
