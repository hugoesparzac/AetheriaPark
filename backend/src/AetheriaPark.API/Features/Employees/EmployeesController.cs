using AetheriaPark.API.Common;
using AetheriaPark.Business.Common;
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
    /// <summary>
    /// List employees with pagination.
    /// </summary>
    /// <remarks>
    /// Admin only.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<EmployeeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<EmployeeResponse>>> GetEmployees(
        [FromQuery] int page = PageRequest.DefaultPage,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        ActionResult? paginationProblem = ValidatePagination(page, pageSize);
        if (paginationProblem is not null)
        {
            return paginationProblem;
        }

        PagedResult<EmployeeResponse> employees = await employeeService.GetPageAsync(
            page,
            pageSize,
            cancellationToken);
        return Ok(employees);
    }

    /// <summary>
    /// Get an employee by identifier.
    /// </summary>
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

    /// <summary>
    /// Create an employee.
    /// </summary>
    /// <remarks>
    /// Document and email must be unique among active employees, ignoring case.
    /// Admin employees cannot hold ride assignments.
    /// </remarks>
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

    /// <summary>
    /// Update an employee.
    /// </summary>
    /// <remarks>
    /// Admins cannot remove their own employee record or demote their own
    /// Admin role.
    /// </remarks>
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

    /// <summary>
    /// Soft-delete an employee.
    /// </summary>
    /// <remarks>
    /// Clears active ride assignments and soft-deletes the linked login account.
    /// </remarks>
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
