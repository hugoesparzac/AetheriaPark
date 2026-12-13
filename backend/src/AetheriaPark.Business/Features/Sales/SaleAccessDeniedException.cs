namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleAccessDeniedException : Exception
{
    public SaleAccessDeniedException()
    {
    }

    public SaleAccessDeniedException(string message)
        : base(message)
    {
    }

    public SaleAccessDeniedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
