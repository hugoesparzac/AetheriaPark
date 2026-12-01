using FluentValidation;

namespace AetheriaPark.Business.Features.Rides;

public sealed class RideRequestValidator : AbstractValidator<RideRequest>
{
    public RideRequestValidator()
    {
        _ = RuleFor(request => request.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("El nombre de la atracción es obligatorio.")
            .Must(name => name is null || name.Trim().Length <= 100)
            .WithMessage("El nombre de la atracción es demasiado largo.");

        _ = RuleFor(request => request.Description)
            .Must(description => description is null || description.Trim().Length <= 500)
            .WithMessage("La descripción es demasiado larga.");

        _ = RuleFor(request => request.TicketPrice)
            .GreaterThan(0m)
            .WithMessage("El precio debe ser mayor que cero.")
            .LessThanOrEqualTo(99_999_999.99m)
            .WithMessage("El precio es demasiado alto.")
            .Must(price => decimal.Round(price, 2) == price)
            .WithMessage("El precio debe tener como máximo dos decimales.");
    }
}
