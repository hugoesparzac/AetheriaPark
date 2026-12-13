namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleTicketCodeConflictException : Exception
{
    public SaleTicketCodeConflictException()
    {
    }

    public SaleTicketCodeConflictException(string message)
        : base(message)
    {
    }

    public SaleTicketCodeConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
