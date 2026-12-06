using AetheriaPark.Business.Common;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Common;

public abstract class AetheriaParkControllerBase : ControllerBase
{
    protected string ActorRole => User.FindFirst("role")?.Value ?? string.Empty;

    protected Guid? ActorEmployeeId =>
        Guid.TryParse(User.FindFirst("sub")?.Value, out Guid employeeId) ? employeeId : null;

    protected Guid? ActorUserId =>
        Guid.TryParse(User.FindFirst("userId")?.Value, out Guid userId) ? userId : null;

    protected async Task<ActionResult?> ValidateRequestAsync<TRequest>(
        IValidator<TRequest> validator,
        TRequest? request,
        CancellationToken cancellationToken)
        where TRequest : class
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await validator.ValidateAsync(request, cancellationToken);
        if (validation.IsValid)
        {
            return null;
        }

        foreach (ValidationFailure failure in validation.Errors)
        {
            ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
        }

        return BadRequest(CreateValidationProblem());
    }

    protected ActionResult? ValidatePagination(int page, int pageSize)
    {
        if (page < 1)
        {
            ModelState.AddModelError(
                nameof(page),
                "La página debe ser mayor o igual a 1.");
        }

        if (!PageRequest.AllowedPageSizes.Contains(pageSize))
        {
            ModelState.AddModelError(
                nameof(pageSize),
                "El tamaño de página debe ser 10, 30 o 100.");
        }

        return ModelState.IsValid ? null : BadRequest(CreateValidationProblem());
    }

    protected ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
