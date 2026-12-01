namespace AetheriaPark.Business.Features.Rides;

public sealed record RideResponse(
    Guid Id,
    string Name,
    string? Description,
    decimal TicketPrice,
    bool IsActive);
