namespace AetheriaPark.Business.Features.Reports;

public sealed record TopBuyerResponse(
    Guid BuyerId,
    string FullName,
    string DocumentNumber,
    int TicketCount,
    decimal NetAmount,
    string Status);
