namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleOverlapException : Exception
{
    public RideScheduleOverlapException()
    {
    }

    public RideScheduleOverlapException(string message)
        : base(message)
    {
    }

    public RideScheduleOverlapException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
