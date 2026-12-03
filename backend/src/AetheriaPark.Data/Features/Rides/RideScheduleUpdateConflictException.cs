namespace AetheriaPark.Data.Features.Rides;

public sealed class RideScheduleUpdateConflictException : Exception
{
    public RideScheduleUpdateConflictException()
    {
    }

    public RideScheduleUpdateConflictException(string message)
        : base(message)
    {
    }

    public RideScheduleUpdateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
