namespace AetheriaPark.Data.Features.Reports;

public sealed record ReportTopBuyerRow(
    Guid BuyerId,
    string FirstName,
    string LastName,
    string DocumentNumber,
    int TicketCount,
    decimal NetAmount,
    DateTimeOffset? DeletedAt);
