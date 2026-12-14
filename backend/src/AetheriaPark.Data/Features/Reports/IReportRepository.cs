namespace AetheriaPark.Data.Features.Reports;

public interface IReportRepository
{
    Task<List<ReportRideOptionRow>> GetRideOptionsAsync(CancellationToken cancellationToken);
}
