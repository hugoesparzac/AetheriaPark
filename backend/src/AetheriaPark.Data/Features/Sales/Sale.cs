using AetheriaPark.Data.Common;
using AetheriaPark.Data.Features.Buyers;
using AetheriaPark.Data.Features.Employees;

namespace AetheriaPark.Data.Features.Sales;

public sealed class Sale : AuditableEntity
{
    public Guid BuyerId { get; init; }

    public Buyer Buyer { get; init; } = null!;

    public Guid EmployeeId { get; init; }

    public Employee Employee { get; init; } = null!;

    public DateTimeOffset SaleDate { get; set; }

    public decimal TotalAmount { get; set; }

    public ICollection<Ticket> Tickets { get; } = [];
}
