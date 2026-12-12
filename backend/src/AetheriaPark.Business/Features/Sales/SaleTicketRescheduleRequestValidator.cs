using FluentValidation;

namespace AetheriaPark.Business.Features.Sales;

public sealed class SaleTicketRescheduleRequestValidator
    : AbstractValidator<SaleTicketRescheduleRequest>
{
    public SaleTicketRescheduleRequestValidator()
    {
        _ = RuleFor(request => request.UsageDate)
            .NotNull()
            .WithMessage("La fecha de uso es obligatoria.");
        _ = RuleFor(request => request.UsageTime)
            .NotNull()
            .WithMessage("La hora de uso es obligatoria.");
    }
}
