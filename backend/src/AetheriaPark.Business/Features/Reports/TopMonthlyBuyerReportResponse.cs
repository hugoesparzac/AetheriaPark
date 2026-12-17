namespace AetheriaPark.Business.Features.Reports;

public sealed record TopMonthlyBuyerReportResponse(
    int Month,
    int Year,
    TopBuyerResponse? Buyer);
