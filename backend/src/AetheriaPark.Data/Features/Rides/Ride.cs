using AetheriaPark.Data.Common;

namespace AetheriaPark.Data.Features.Rides;

public sealed class Ride : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal TicketPrice { get; set; }

    public bool IsActive { get; set; }
}
