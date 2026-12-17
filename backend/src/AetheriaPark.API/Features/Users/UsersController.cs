using AetheriaPark.API.Common;
using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Business.Features.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AetheriaPark.API.Features.Users;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public sealed class UsersController(
    UserService userService,
    UserCreateRequestValidator userCreateRequestValidator,
    UserUpdateRequestValidator userUpdateRequestValidator,
    UserStatusRequestValidator userStatusRequestValidator) : AetheriaParkControllerBase
{
    /// <summary>
    /// List login accounts with pagination.
    /// </summary>
    /// <remarks>
    /// Admin only.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<UserResponse>>> GetUsers(
        [FromQuery] int page = PageRequest.DefaultPage,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        ActionResult? paginationProblem = ValidatePagination(page, pageSize);
        if (paginationProblem is not null)
        {
            return paginationProblem;
        }

        PagedResult<UserResponse> users = await userService.GetPageAsync(
            page,
            pageSize,
            cancellationToken);
        return Ok(users);
    }

    /// <summary>
    /// List employees available for a login account.
    /// </summary>
    /// <remarks>
    /// Admin only; unpaged.
    /// </remarks>
    [HttpGet("available-employees")]
    [ProducesResponseType<EmployeeOptionResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeOptionResponse>>> GetAvailableEmployees(
        CancellationToken cancellationToken)
    {
        List<EmployeeOptionResponse> employees =
            await userService.GetAvailableEmployeesAsync(cancellationToken);
        return Ok(employees);
    }

    /// <summary>
    /// Create a login account for an employee.
    /// </summary>
    /// <remarks>
    /// One active account per employee. Passwords must be 8-128 characters and
    /// include uppercase, lowercase, digit, and special character classes.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<UserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> CreateUser(
        [FromBody] UserCreateRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem =
            await ValidateRequestAsync(userCreateRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        UserResponse response = await userService.CreateAsync(request!, cancellationToken);
        return Created(
            new Uri($"/api/users/{response.Id}", UriKind.Relative),
            response);
    }

    /// <summary>
    /// Update a login account.
    /// </summary>
    /// <remarks>
    /// A blank password keeps the current hash. Admins cannot deactivate or
    /// remove their own account.
    /// </remarks>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> UpdateUser(
        Guid id,
        [FromBody] UserUpdateRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem =
            await ValidateRequestAsync(userUpdateRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        Guid? actorUserId = ActorUserId;
        if (actorUserId is null)
        {
            return CreateUnauthorizedProblem();
        }

        UserResponse response = await userService.UpdateAsync(
            id,
            actorUserId.Value,
            request!,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Activate or deactivate a login account.
    /// </summary>
    /// <remarks>
    /// Deactivation invalidates existing sessions on the next authenticated
    /// request.
    /// </remarks>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> UpdateUserStatus(
        Guid id,
        [FromBody] UserStatusRequest? request,
        CancellationToken cancellationToken)
    {
        ActionResult? validationProblem =
            await ValidateRequestAsync(userStatusRequestValidator, request, cancellationToken);
        if (validationProblem is not null)
        {
            return validationProblem;
        }

        Guid? actorUserId = ActorUserId;
        if (actorUserId is null)
        {
            return CreateUnauthorizedProblem();
        }

        UserResponse response = await userService.UpdateStatusAsync(
            id,
            actorUserId.Value,
            request!.IsActive!.Value,
            cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Remove a login account.
    /// </summary>
    /// <remarks>
    /// Frees the username and employee for a new account.
    /// </remarks>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteUser(
        Guid id,
        CancellationToken cancellationToken)
    {
        Guid? actorUserId = ActorUserId;
        if (actorUserId is null)
        {
            return CreateUnauthorizedProblem();
        }

        await userService.DeleteAsync(
            id,
            actorUserId.Value,
            cancellationToken);
        return NoContent();
    }

    private UnauthorizedObjectResult CreateUnauthorizedProblem() =>
        Unauthorized(new ProblemDetails
        {
            Title = "Sesión inválida",
            Detail = "La sesión no identifica una cuenta de acceso.",
            Status = StatusCodes.Status401Unauthorized,
        });
}
