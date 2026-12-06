namespace AetheriaPark.Business.Features.Buyers;

public sealed class BuyerConcurrencyConflictException : Exception
{
    public BuyerConcurrencyConflictException()
    {
    }

    public BuyerConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public BuyerConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
