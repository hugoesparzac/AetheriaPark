using AetheriaPark.Data.Common;

namespace AetheriaPark.Data.Features.Buyers;

public sealed class Buyer : AuditableEntity
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string DocumentNumber { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? Phone { get; set; }
}
