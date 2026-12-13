namespace AetheriaPark.Data.Features.Sales;

public readonly record struct SaleSlotKey(
    Guid RideId,
    DateOnly UsageDate,
    TimeOnly UsageTime);
