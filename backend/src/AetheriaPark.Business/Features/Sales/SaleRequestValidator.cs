using FluentValidation;

namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleRequestValidator : AbstractValidator<SaleRequest>
{
    public SaleRequestValidator()
    {
        _ = RuleFor(request => request.Tickets)
            .NotNull()
            .WithMessage("La venta debe incluir al menos un ticket.");
        _ = RuleFor(request => request.Tickets)
            .NotEmpty()
            .WithMessage("La venta debe incluir al menos un ticket.");
        _ = RuleForEach(request => request.Tickets)
            .NotNull()
            .WithMessage("Cada ticket debe incluir sus datos.");
        _ = RuleForEach(request => request.Tickets)
            .SetValidator(new SaleTicketRequestValidator());
    }
}

public sealed class SaleTicketRequestValidator : AbstractValidator<SaleTicketRequest>
{
    public SaleTicketRequestValidator()
    {
        _ = RuleFor(ticket => ticket.RideId)
            .NotEmpty()
            .WithMessage("La atracción del ticket es obligatoria.");
    }
}
