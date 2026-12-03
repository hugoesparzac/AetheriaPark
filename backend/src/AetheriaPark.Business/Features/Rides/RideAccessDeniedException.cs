namespace AetheriaPark.Business.Features.Rides;

public sealed class RideAccessDeniedException : Exception
{
    public RideAccessDeniedException()
    {
    }

    public RideAccessDeniedException(string message)
        : base(message)
    {
    }

    public RideAccessDeniedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
