namespace AetheriaPark.Business.Features.Rides;

public sealed class RideNotFoundException : Exception
{
    public RideNotFoundException()
    {
    }

    public RideNotFoundException(string message)
        : base(message)
    {
    }

    public RideNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
