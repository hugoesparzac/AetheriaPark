namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleNotFoundException : Exception
{
    public SaleNotFoundException()
    {
    }

    public SaleNotFoundException(string message)
        : base(message)
    {
    }

    public SaleNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
