namespace AetheriaPark.Business.Features.Rides;

public sealed record RideRequest(
    string Name,
    string? Description,
    decimal TicketPrice,
    bool IsActive = true);
