namespace AetheriaPark.Business.Features.Reports;

public sealed record ReportContextResponse(
    DateOnly ParkDate,
    string ParkTimeZone,
    IReadOnlyList<ReportRideOptionResponse> Rides);
