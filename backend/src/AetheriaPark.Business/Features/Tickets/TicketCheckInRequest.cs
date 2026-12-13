namespace AetheriaPark.Business.Features.Tickets;

public sealed record TicketCheckInRequest(
    Guid RideId,
    string TicketCode);
