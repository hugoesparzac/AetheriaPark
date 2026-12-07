namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleSlotUnavailableException : Exception
{
    public SaleSlotUnavailableException()
    {
    }

    public SaleSlotUnavailableException(string message)
        : base(message)
    {
    }

    public SaleSlotUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
