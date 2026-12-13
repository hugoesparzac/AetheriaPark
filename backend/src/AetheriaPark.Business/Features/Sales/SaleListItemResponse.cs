namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleListItemResponse(
    Guid Id,
    string BuyerFullName,
    string BuyerDocumentNumber,
    DateTimeOffset SaleDate,
    decimal TotalAmount,
    int TicketCount);
