namespace AetheriaPark.Business.Features.Buyers;

public sealed class BuyerNotFoundException : Exception
{
    public BuyerNotFoundException()
    {
    }

    public BuyerNotFoundException(string message)
        : base(message)
    {
    }

    public BuyerNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
