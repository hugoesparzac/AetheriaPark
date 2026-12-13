using AetheriaPark.Data.Features.Sales;

namespace AetheriaPark.Data.Features.Tickets;

public interface ITicketCheckInRepository
{
    Task<Ticket?> FindActiveTicketByCodeAsync(
        string ticketCode,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
