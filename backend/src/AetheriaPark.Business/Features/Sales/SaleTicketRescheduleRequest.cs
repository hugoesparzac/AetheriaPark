namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleTicketRescheduleRequest(
    DateOnly? UsageDate,
    TimeOnly? UsageTime);
