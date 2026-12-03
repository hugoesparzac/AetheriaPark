using FluentValidation;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleRequestValidator : AbstractValidator<RideScheduleRequest>
{
    public RideScheduleRequestValidator()
    {
        _ = RuleFor(request => request.DayOfWeek)
            .Must(dayOfWeek => dayOfWeek is null or >= 0 and <= 6)
            .WithMessage("El día de la semana debe estar entre domingo (0) y sábado (6).");

        _ = RuleFor(request => request.EndTime)
            .Must((request, endTime) => endTime > request.StartTime)
            .WithMessage("La hora de cierre debe ser posterior a la hora de apertura.");
    }
}
