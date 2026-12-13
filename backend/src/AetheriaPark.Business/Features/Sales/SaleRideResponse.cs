namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleRideResponse(
    Guid Id,
    string Name,
    decimal TicketPrice);
