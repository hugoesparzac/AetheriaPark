using FluentValidation;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideRequestValidator : AbstractValidator<RideRequest>
{
    public RideRequestValidator()
    {
        _ = RuleFor(request => request.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("El nombre de la atracción es obligatorio.")
            .MaximumLength(100)
            .WithMessage("El nombre de la atracción es demasiado largo.");

        _ = RuleFor(request => request.Description)
            .MaximumLength(500)
            .WithMessage("La descripción es demasiado larga.");

        _ = RuleFor(request => request.TicketPrice)
            .GreaterThan(0m)
            .WithMessage("El precio debe ser mayor que cero.")
            .PrecisionScale(10, 2, true)
            .WithMessage("El precio debe tener como máximo dos decimales.");
    }
}
