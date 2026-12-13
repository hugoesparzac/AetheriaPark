namespace AetheriaPark.Business.Features.Sales;

public sealed record SaleSlotResponse(
    TimeOnly StartTime,
    TimeOnly EndTime,
    int Capacity,
    int Remaining,
    bool IsPast);
