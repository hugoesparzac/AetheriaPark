using FluentValidation;

namespace AetheriaPark.Business.Features.Auth;

public sealed class SignInRequestValidator : AbstractValidator<SignInRequest>
{
    public SignInRequestValidator()
    {
        _ = RuleFor(request => request.Username)
            .NotEmpty()
            .WithMessage("El usuario es obligatorio.")
            .MaximumLength(50)
            .WithMessage("El usuario es demasiado largo.");

        _ = RuleFor(request => request.Password)
            .NotEmpty()
            .WithMessage("La contraseña es obligatoria.")
            .MaximumLength(128)
            .WithMessage("La contraseña es demasiado larga.");
    }
}
