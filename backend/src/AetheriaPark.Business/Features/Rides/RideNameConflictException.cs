namespace AetheriaPark.Business.Features.Rides;

public sealed class RideNameConflictException : Exception
{
    public RideNameConflictException()
    {
    }

    public RideNameConflictException(string message)
        : base(message)
    {
    }

    public RideNameConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
