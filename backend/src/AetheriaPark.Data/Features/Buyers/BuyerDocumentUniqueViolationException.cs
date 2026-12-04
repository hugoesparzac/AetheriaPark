namespace AetheriaPark.Data.Features.Buyers;

public sealed class BuyerDocumentUniqueViolationException : Exception
{
    public BuyerDocumentUniqueViolationException()
    {
    }

    public BuyerDocumentUniqueViolationException(string message)
        : base(message)
    {
    }

    public BuyerDocumentUniqueViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
