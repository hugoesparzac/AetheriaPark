using FluentValidation;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideScheduleRequestValidator : AbstractValidator<RideScheduleRequest>
{
    public RideScheduleRequestValidator()
    {
        _ = RuleFor(request => request.DayOfWeek)
            .Must(dayOfWeek => dayOfWeek is null or >= 0 and <= 6)
            .WithMessage("El día de la semana debe estar entre domingo (0) y sábado (6).");

        _ = RuleFor(request => request.SlotDurationMinutes)
            .GreaterThan(0)
            .WithMessage("La duración de la franja debe ser mayor que cero.");

        _ = RuleFor(request => request.SlotCapacity)
            .GreaterThan(0)
            .WithMessage("La capacidad por franja debe ser mayor que cero.");

        _ = RuleFor(request => request.EndTime)
            .Must((request, endTime) => endTime > request.StartTime)
            .WithMessage("La hora de cierre debe ser posterior a la hora de apertura.");

        _ = RuleFor(request => request.EndTime)
            .Must((request, endTime) => IsWindowAligned(
                request.StartTime,
                endTime,
                request.SlotDurationMinutes))
            .When(request =>
                request.EndTime > request.StartTime
                && request.SlotDurationMinutes > 0)
            .WithMessage(
                "La duración de la ventana debe ser al menos una franja "
                + "y múltiplo exacto de la duración de la franja.");
    }

    private static bool IsWindowAligned(
        TimeOnly startTime,
        TimeOnly endTime,
        int slotDurationMinutes)
    {
        TimeSpan window = endTime - startTime;
        return window.TotalMinutes >= slotDurationMinutes
            && window.TotalMinutes % slotDurationMinutes == 0;
    }
}
