namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleRideUnavailableException : Exception
{
    public SaleRideUnavailableException()
    {
    }

    public SaleRideUnavailableException(string message)
        : base(message)
    {
    }

    public SaleRideUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
