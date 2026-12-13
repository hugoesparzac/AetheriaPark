namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleRequest(
    Guid BuyerId,
    IReadOnlyList<SaleTicketRequest> Tickets);

public sealed record SaleTicketRequest(
    Guid RideId,
    DateOnly UsageDate,
    TimeOnly UsageTime);
