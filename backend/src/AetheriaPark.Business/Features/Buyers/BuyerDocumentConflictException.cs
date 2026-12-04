namespace AetheriaPark.Business.Features.Buyers;

public sealed class BuyerDocumentConflictException : Exception
{
    public BuyerDocumentConflictException()
    {
    }

    public BuyerDocumentConflictException(string message)
        : base(message)
    {
    }

    public BuyerDocumentConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
