namespace AetheriaPark.Business.Features.Sales;

public sealed class TicketActionNotAllowedException : Exception
{
    public TicketActionNotAllowedException()
    {
    }

    public TicketActionNotAllowedException(string message)
        : base(message)
    {
    }

    public TicketActionNotAllowedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
