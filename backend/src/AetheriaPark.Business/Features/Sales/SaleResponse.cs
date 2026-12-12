using AetheriaPark.Business.Features.Buyers;

namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleResponse(
    Guid Id,
    BuyerResponse Buyer,
    DateTimeOffset SaleDate,
    decimal TotalAmount,
    IReadOnlyList<SaleTicketResponse> Tickets);

public sealed record SaleTicketResponse(
    Guid Id,
    string TicketCode,
    Guid RideId,
    string RideName,
    DateOnly UsageDate,
    TimeOnly UsageTime,
    decimal UnitPrice,
    short RescheduleCount,
    DateTimeOffset? CheckedInAt,
    bool CanReschedule,
    bool CanCancel);
