namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleDateWindowException : Exception
{
    public SaleDateWindowException()
    {
    }

    public SaleDateWindowException(string message)
        : base(message)
    {
    }

    public SaleDateWindowException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
