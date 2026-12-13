namespace AetheriaPark.Business.Features.Buyers;

public sealed record BuyerResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string DocumentNumber,
    string? Email,
    string? Phone);
