namespace AetheriaPark.Data.Features.Sales;

public sealed record SaleListRow(
    Guid Id,
    string BuyerFirstName,
    string BuyerLastName,
    string BuyerDocumentNumber,
    DateTimeOffset SaleDate,
    decimal TotalAmount,
    int TicketCount);
