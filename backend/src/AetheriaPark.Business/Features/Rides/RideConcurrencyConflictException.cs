namespace AetheriaPark.Business.Features.Rides;

public sealed class RideConcurrencyConflictException : Exception
{
    public RideConcurrencyConflictException()
    {
    }

    public RideConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public RideConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
