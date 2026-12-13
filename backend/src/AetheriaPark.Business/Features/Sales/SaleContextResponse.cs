namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleContextResponse(
    DateOnly ParkDate,
    DateOnly WindowEndDate,
    string ParkTimeZone);
