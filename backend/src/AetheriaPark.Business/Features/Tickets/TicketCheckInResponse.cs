namespace AetheriaPark.Business.Features.Tickets;

public sealed record TicketCheckInResponse(
    Guid TicketId,
    string TicketCode,
    Guid RideId,
    string RideName,
    DateOnly UsageDate,
    TimeOnly UsageTime,
    string BuyerFirstName,
    string BuyerLastName,
    string BuyerDocumentNumber,
    DateTimeOffset CheckedInAt,
    string ParkTimeZone);
