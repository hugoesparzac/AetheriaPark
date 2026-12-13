namespace AetheriaPark.Data.Features.Sales;

public sealed class TicketCodeCollisionException : Exception
{
    public TicketCodeCollisionException()
    {
    }

    public TicketCodeCollisionException(string message)
        : base(message)
    {
    }

    public TicketCodeCollisionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
