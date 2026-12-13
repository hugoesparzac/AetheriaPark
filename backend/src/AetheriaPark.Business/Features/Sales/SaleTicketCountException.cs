namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleTicketCountException : Exception
{
    public SaleTicketCountException()
    {
    }

    public SaleTicketCountException(string message)
        : base(message)
    {
    }

    public SaleTicketCountException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
