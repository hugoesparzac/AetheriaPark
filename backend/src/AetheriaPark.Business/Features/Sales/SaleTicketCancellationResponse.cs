namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleTicketCancellationResponse(
    decimal TotalAmount,
    bool SaleCanceled);
