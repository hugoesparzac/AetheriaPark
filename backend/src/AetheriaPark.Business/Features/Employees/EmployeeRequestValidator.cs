using System.Net.Mail;
using AetheriaPark.Data.Features.Employees;
using FluentValidation;

namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeRequestValidator : AbstractValidator<EmployeeRequest>
{
    public EmployeeRequestValidator()
    {
        _ = RuleFor(request => request.FirstName)
            .Must(firstName => !string.IsNullOrWhiteSpace(firstName))
            .WithMessage("El nombre es obligatorio.");
        _ = RuleFor(request => request.FirstName)
            .Must(firstName => firstName is null || firstName.Trim().Length <= 100)
            .WithMessage("El nombre es demasiado largo.");

        _ = RuleFor(request => request.LastName)
            .Must(lastName => !string.IsNullOrWhiteSpace(lastName))
            .WithMessage("El apellido es obligatorio.");
        _ = RuleFor(request => request.LastName)
            .Must(lastName => lastName is null || lastName.Trim().Length <= 100)
            .WithMessage("El apellido es demasiado largo.");

        _ = RuleFor(request => request.DocumentNumber)
            .Must(documentNumber => !string.IsNullOrWhiteSpace(documentNumber))
            .WithMessage("El número de documento es obligatorio.");
        _ = RuleFor(request => request.DocumentNumber)
            .Must(documentNumber => documentNumber is null || documentNumber.Trim().Length <= 30)
            .WithMessage("El número de documento es demasiado largo.");

        _ = RuleFor(request => request.Email)
            .Must(email => !string.IsNullOrWhiteSpace(email))
            .WithMessage("El correo electrónico es obligatorio.");
        _ = RuleFor(request => request.Email)
            .Must(email => email is null || email.Trim().Length <= 255)
            .WithMessage("El correo electrónico es demasiado largo.");
        _ = RuleFor(request => request.Email)
            .Must(IsValidEmail)
            .When(request => !string.IsNullOrWhiteSpace(request.Email))
            .WithMessage("El correo electrónico no es válido.");

        _ = RuleFor(request => request.Phone)
            .Must(phone => phone is null || phone.Trim().Length <= 30)
            .WithMessage("El teléfono es demasiado largo.");

        _ = RuleFor(request => request.Role)
            .Must(IsValidRole)
            .WithMessage("El rol debe ser Admin o RideOperator.");
    }

    private static bool IsValidEmail(string? email)
    {
        if (email is null)
        {
            return false;
        }

        string trimmedEmail = email.Trim();
        return !trimmedEmail.Any(char.IsWhiteSpace)
            && !trimmedEmail.EndsWith('.')
            && MailAddress.TryCreate(trimmedEmail, out MailAddress? address)
            && string.Equals(address.Address, trimmedEmail, StringComparison.Ordinal)
            && address.Host.Contains('.', StringComparison.Ordinal)
            && !address.Host.StartsWith('[');
    }

    private static bool IsValidRole(string? role)
    {
        if (role is null)
        {
            return false;
        }

        string trimmedRole = role.Trim();
        return trimmedRole is nameof(EmployeeRole.Admin) or nameof(EmployeeRole.RideOperator);
    }
}
