namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleConcurrencyConflictException : Exception
{
    public SaleConcurrencyConflictException()
    {
    }

    public SaleConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public SaleConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
