namespace AetheriaPark.Data.Features.Sales;

public sealed class SaleUpdateConflictException : Exception
{
    public SaleUpdateConflictException()
    {
    }

    public SaleUpdateConflictException(string message)
        : base(message)
    {
    }

    public SaleUpdateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
