using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Tickets;

public sealed class TicketCheckInRepository(AetheriaParkDbContext dbContext)
    : ITicketCheckInRepository
{
    public async Task<Ticket?> FindActiveTicketByCodeAsync(
        string ticketCode,
        CancellationToken cancellationToken) =>
        await dbContext.Tickets
            .IgnoreQueryFilters()
            .Include(ticket => ticket.Sale)
            .ThenInclude(sale => sale.Buyer)
            .SingleOrDefaultAsync(
                ticket => ticket.TicketCode == ticketCode
                    && ticket.DeletedAt == null
                    && ticket.Sale.DeletedAt == null,
                cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new SaleUpdateConflictException(
                "The ticket was modified by another user.",
                exception);
        }
    }
}
