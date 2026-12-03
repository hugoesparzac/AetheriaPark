namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleNotFoundException : Exception
{
    public RideScheduleNotFoundException()
    {
    }

    public RideScheduleNotFoundException(string message)
        : base(message)
    {
    }

    public RideScheduleNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
