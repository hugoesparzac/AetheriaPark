using AetheriaPark.API.Common;
using AetheriaPark.Business.Features.Employees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Employees;

[ApiController]
[Route("api/employees")]
[Authorize(Roles = "Admin")]
public sealed class EmployeesController(
    EmployeeService employeeService,
    EmployeeRequestValidator employeeRequestValidator) : AetheriaParkControllerBase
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

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeResponse>> GetEmployee(
        Guid id,
        CancellationToken cancellationToken)
    {
        EmployeeResponse employee = await employeeService.GetByIdAsync(
            id,
            cancellationToken);
        return Ok(employee);
    }

    [HttpPost]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> CreateEmployee(
        [FromBody] EmployeeRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem =
            await ValidateRequestAsync(employeeRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        EmployeeResponse response = await employeeService.CreateAsync(
            request!,
            cancellationToken);
        return Created(
            new Uri($"/api/employees/{response.Id}", UriKind.Relative),
            response);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeResponse>> UpdateEmployee(
        Guid id,
        [FromBody] EmployeeRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem =
            await ValidateRequestAsync(employeeRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        EmployeeResponse response = await employeeService.UpdateAsync(
            id,
            ActorEmployeeId,
            request!,
            cancellationToken);
        return Ok(response);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteEmployee(
        Guid id,
        CancellationToken cancellationToken)
    {
        await employeeService.DeleteAsync(
            id,
            ActorEmployeeId,
            cancellationToken);
        return NoContent();
    }
}
