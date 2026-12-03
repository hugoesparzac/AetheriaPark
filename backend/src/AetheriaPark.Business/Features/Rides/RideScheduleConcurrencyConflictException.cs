namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleConcurrencyConflictException : Exception
{
    public RideScheduleConcurrencyConflictException()
    {
    }

    public RideScheduleConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public RideScheduleConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
