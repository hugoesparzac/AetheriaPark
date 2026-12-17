namespace AetheriaPark.Business.Features.Reports;

public sealed record OperatorAssignedRideResponse(Guid RideId, string Name, string Status);
