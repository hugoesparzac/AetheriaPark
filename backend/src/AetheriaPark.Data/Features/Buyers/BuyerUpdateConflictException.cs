namespace AetheriaPark.Data.Features.Buyers;

public sealed class BuyerUpdateConflictException : Exception
{
    public BuyerUpdateConflictException()
    {
    }

    public BuyerUpdateConflictException(string message)
        : base(message)
    {
    }

    public BuyerUpdateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
