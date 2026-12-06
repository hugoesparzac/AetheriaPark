using AetheriaPark.API.Common;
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
    [HttpGet]
    [ProducesResponseType<UserResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> GetUsers(
        CancellationToken cancellationToken)
    {
        List<UserResponse> users = await userService.GetAllAsync(cancellationToken);
        return Ok(users);
    }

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
