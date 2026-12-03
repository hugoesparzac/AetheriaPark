using FluentValidation;

namespace AetheriaPark.Business.Features.Users;

public sealed class UserCreateRequestValidator : AbstractValidator<UserCreateRequest>
{
    public UserCreateRequestValidator()
    {
        _ = RuleFor(request => request.EmployeeId)
            .NotEmpty()
            .WithMessage("El empleado es obligatorio.");
        _ = RuleFor(request => request.IsActive)
            .NotNull()
            .WithMessage("El estado de la cuenta es obligatorio.");

        _ = RuleFor(request => request.Username)
            .Must(username => !string.IsNullOrWhiteSpace(username))
            .WithMessage("El nombre de usuario es obligatorio.");
        _ = RuleFor(request => request.Username)
            .Must(username => username is null
                || username.Trim().Length <= UserCredentialRules.MaxUsernameLength)
            .WithMessage("El nombre de usuario no debe superar 50 caracteres.");

        _ = RuleFor(request => request.Password)
            .Must(password => !string.IsNullOrWhiteSpace(password))
            .WithMessage("La contraseña es obligatoria.");
        _ = RuleFor(request => request.Password)
            .Must(UserCredentialRules.HasMinimumLength)
            .When(request => !string.IsNullOrWhiteSpace(request.Password))
            .WithMessage("La contraseña debe tener al menos 8 caracteres.");
        _ = RuleFor(request => request.Password)
            .Must(UserCredentialRules.HasMaximumLength)
            .When(request => !string.IsNullOrWhiteSpace(request.Password))
            .WithMessage("La contraseña no debe superar 128 caracteres.");
        _ = RuleFor(request => request.Password)
            .Must(UserCredentialRules.HasUppercase)
            .When(request => !string.IsNullOrWhiteSpace(request.Password))
            .WithMessage("La contraseña debe incluir al menos una letra mayúscula.");
        _ = RuleFor(request => request.Password)
            .Must(UserCredentialRules.HasLowercase)
            .When(request => !string.IsNullOrWhiteSpace(request.Password))
            .WithMessage("La contraseña debe incluir al menos una letra minúscula.");
        _ = RuleFor(request => request.Password)
            .Must(UserCredentialRules.HasDigit)
            .When(request => !string.IsNullOrWhiteSpace(request.Password))
            .WithMessage("La contraseña debe incluir al menos un número.");
        _ = RuleFor(request => request.Password)
            .Must(UserCredentialRules.HasSpecialCharacter)
            .When(request => !string.IsNullOrWhiteSpace(request.Password))
            .WithMessage("La contraseña debe incluir al menos un carácter especial.");
    }
}
