using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Rides;

namespace AetheriaPark.Data.Features.Sales;

public sealed class Ticket : AuditableEntity
{
    public Guid SaleId { get; init; }

    public Sale Sale { get; init; } = null!;

    public Guid RideId { get; init; }

    public Ride Ride { get; init; } = null!;

    public string TicketCode { get; set; } = string.Empty;

    public DateOnly UsageDate { get; set; }

    public TimeOnly UsageTime { get; set; }

    public decimal UnitPrice { get; set; }

    public short RescheduleCount { get; set; }

    public DateTimeOffset? CheckedInAt { get; set; }

    public Guid? CheckedInByEmployeeId { get; set; }

    public Employee? CheckedInByEmployee { get; init; }
}
