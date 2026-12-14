namespace AetheriaPark.Business.Features.Reports;

public sealed class ReportRideNotFoundException : Exception
{
    public ReportRideNotFoundException()
    {
    }

    public ReportRideNotFoundException(string message)
        : base(message)
    {
    }

    public ReportRideNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
