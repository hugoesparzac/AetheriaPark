using FluentValidation;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleRequestValidator : AbstractValidator<RideScheduleRequest>
{
    public RideScheduleRequestValidator()
    {
        _ = RuleFor(request => request.EndTime)
            .Must((request, endTime) => endTime > request.StartTime)
            .WithMessage("La hora de cierre debe ser posterior a la hora de apertura.");
    }
}
