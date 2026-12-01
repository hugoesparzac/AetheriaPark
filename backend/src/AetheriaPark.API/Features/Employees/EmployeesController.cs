using AetheriaPark.Business.Features.Employees;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Employees;

[ApiController]
[Route("api/employees")]
[Authorize(Roles = "Admin")]
public sealed class EmployeesController(
    EmployeeService employeeService,
    EmployeeRequestValidator employeeRequestValidator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<EmployeeResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeResponse>>> GetEmployees(
        CancellationToken cancellationToken)
    {
        List<EmployeeResponse> employees =
            await employeeService.GetAllAsync(cancellationToken);
        return Ok(employees);
    }

    [HttpPost]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> CreateEmployee(
        [FromBody] EmployeeRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            ModelState.AddModelError("request", "El cuerpo de la solicitud es obligatorio.");
            return BadRequest(CreateValidationProblem());
        }

        ValidationResult validation = await employeeRequestValidator.ValidateAsync(
            request,
            cancellationToken);
        if (!validation.IsValid)
        {
            foreach (ValidationFailure failure in validation.Errors)
            {
                ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
            }

            return BadRequest(CreateValidationProblem());
        }

        try
        {
            EmployeeResponse response = await employeeService.CreateAsync(
                request,
                cancellationToken);
            return Created(
                new Uri($"/api/employees/{response.Id}", UriKind.Relative),
                response);
        }
        catch (EmployeeDocumentConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Documento duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (EmployeeEmailConflictException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Correo duplicado",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
            });
        }
        catch (EmployeeRideAssignmentException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Asignación inválida",
                Detail = exception.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
    }

    private ValidationProblemDetails CreateValidationProblem() =>
        new(ModelState)
        {
            Title = "Datos inválidos",
            Detail = "Revisa los campos del formulario.",
            Status = StatusCodes.Status400BadRequest,
        };
}
