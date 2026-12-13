using AetheriaPark.Business.Features.Buyers;

namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleDetailResponse(
    Guid Id,
    string EmployeeName,
    BuyerResponse Buyer,
    DateTimeOffset SaleDate,
    decimal TotalAmount,
    IReadOnlyList<SaleTicketResponse> Tickets);
