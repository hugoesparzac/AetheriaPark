using FluentValidation;

namespace AetheriaPark.Business.Features.Users;

public sealed class UserStatusRequestValidator : AbstractValidator<UserStatusRequest>
{
    public UserStatusRequestValidator()
    {
        _ = RuleFor(request => request.IsActive)
            .NotNull()
            .WithMessage("El estado de la cuenta es obligatorio.");
    }
}
