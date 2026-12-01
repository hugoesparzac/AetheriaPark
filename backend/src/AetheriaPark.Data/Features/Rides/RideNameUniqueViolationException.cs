namespace AetheriaPark.Data.Features.Rides;

public sealed class RideNameUniqueViolationException : Exception
{
    public RideNameUniqueViolationException()
    {
    }

    public RideNameUniqueViolationException(string message)
        : base(message)
    {
    }

    public RideNameUniqueViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
