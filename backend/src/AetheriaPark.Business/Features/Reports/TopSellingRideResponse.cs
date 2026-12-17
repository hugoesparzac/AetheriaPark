namespace AetheriaPark.Business.Features.Reports;

public sealed record TopSellingRideResponse(
    Guid RideId,
    string Name,
    int TicketCount,
    decimal NetRevenue,
    string Status);
