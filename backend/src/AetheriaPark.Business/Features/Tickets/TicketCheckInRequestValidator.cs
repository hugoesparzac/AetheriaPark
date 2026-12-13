using FluentValidation;

namespace AetheriaPark.Business.Features.Tickets;

public sealed class TicketCheckInRequestValidator : AbstractValidator<TicketCheckInRequest>
{
    public TicketCheckInRequestValidator()
    {
        _ = RuleFor(request => request.RideId)
            .NotEmpty()
            .WithMessage("Selecciona una atracción.");
        _ = RuleFor(request => request.TicketCode)
            .NotEmpty()
            .WithMessage("Ingresa el código del ticket.")
            .Must(code => code.Trim().Length <= 32)
            .WithMessage("El código del ticket no debe superar 32 caracteres.");
    }
}
