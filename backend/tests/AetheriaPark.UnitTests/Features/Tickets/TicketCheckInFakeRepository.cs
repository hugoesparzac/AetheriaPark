using AetheriaPark.Data.Features.Sales;
using AetheriaPark.Data.Features.Tickets;

namespace AetheriaPark.UnitTests.Features.Tickets;

internal sealed class TicketCheckInFakeRepository : ITicketCheckInRepository
{
    public Ticket? Ticket { get; set; }

    public bool ThrowSaveConflict { get; set; }

    public int SaveCalls { get; private set; }

    public string? LastRequestedTicketCode { get; private set; }

    public Task<Ticket?> FindActiveTicketByCodeAsync(
        string ticketCode,
        CancellationToken cancellationToken)
    {
        LastRequestedTicketCode = ticketCode;
        Ticket? match = Ticket is not null
            && string.Equals(Ticket.TicketCode, ticketCode, StringComparison.Ordinal)
            ? Ticket
            : null;
        return Task.FromResult(match);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        SaveCalls++;
        if (ThrowSaveConflict)
        {
            throw new SaleUpdateConflictException("The ticket was modified by another user.");
        }

        return Task.CompletedTask;
    }
}
