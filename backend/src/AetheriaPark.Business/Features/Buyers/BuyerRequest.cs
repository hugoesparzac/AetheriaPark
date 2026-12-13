namespace AetheriaPark.Business.Features.Buyers;

public sealed record BuyerRequest(
    string FirstName,
    string LastName,
    string DocumentNumber,
    string? Email,
    string? Phone);
