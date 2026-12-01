namespace AetheriaPark.Data.Features.Rides;

public sealed class RideUpdateConflictException : Exception
{
    public RideUpdateConflictException()
    {
    }

    public RideUpdateConflictException(string message)
        : base(message)
    {
    }

    public RideUpdateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
