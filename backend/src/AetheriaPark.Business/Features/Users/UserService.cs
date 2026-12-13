using AetheriaPark.Business.Common;
using AetheriaPark.Business.Features.Employees;
using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.Business.Features.Users;

public sealed class UserService(
    IUserRepository userRepository,
    IEmployeeRepository employeeRepository)
{
    public async Task<UserResponse> CreateAsync(
        UserCreateRequest request,
        CancellationToken cancellationToken)
    {
        bool isActive = RequireIsActive(request.IsActive);
        Employee employee = await employeeRepository.FindByIdAsync(
            request.EmployeeId,
            cancellationToken)
            ?? throw new UserEmployeeNotFoundException("El empleado no existe o fue eliminado.");

        if (await userRepository.ExistsByEmployeeIdAsync(employee.Id, cancellationToken))
        {
            throw new UserEmployeeAccountConflictException(
                "El empleado ya tiene una cuenta de acceso.");
        }

        string username = request.Username.Trim();
        if (await userRepository.ExistsByUsernameAsync(username, null, cancellationToken))
        {
            throw new UserUsernameConflictException(
                "Ya existe una cuenta con ese nombre de usuario.");
        }

        User user = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            IsActive = isActive,
        };

        await userRepository.AddAsync(user, cancellationToken);
        await SaveChangesAsync(cancellationToken);

        return ToResponse(user, employee);
    }

    public async Task<PagedResult<UserResponse>> GetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        int totalCount = await userRepository.CountAsync(cancellationToken);
        List<User> users = await userRepository.GetPageAsync(
            PageRequest.GetSkip(page, pageSize),
            pageSize,
            cancellationToken);
        var items = users
            .Select(user => ToResponse(user, user.Employee))
            .ToList();
        return new PagedResult<UserResponse>(items, page, pageSize, totalCount);
    }

    public async Task<List<EmployeeOptionResponse>> GetAvailableEmployeesAsync(
        CancellationToken cancellationToken)
    {
        List<Employee> employees =
            await employeeRepository.GetAvailableForAccountAsync(cancellationToken);
        return employees
            .Select(employee => new EmployeeOptionResponse(
                employee.Id,
                $"{employee.FirstName} {employee.LastName}",
                employee.Role.ToString()))
            .ToList();
    }

    public async Task<UserResponse> UpdateAsync(
        Guid userId,
        Guid? actorUserId,
        UserUpdateRequest request,
        CancellationToken cancellationToken)
    {
        User user = await userRepository.FindByIdWithEmployeeAsync(userId, cancellationToken)
            ?? throw new UserNotFoundException("La cuenta de acceso no existe.");
        bool isActive = RequireIsActive(request.IsActive);

        if (actorUserId == user.Id && !isActive)
        {
            throw new UserSelfDeactivationException(
                "No puedes desactivar tu propia cuenta de acceso.");
        }

        string username = request.Username.Trim();
        if (await userRepository.ExistsByUsernameAsync(username, user.Id, cancellationToken))
        {
            throw new UserUsernameConflictException(
                "Ya existe una cuenta con ese nombre de usuario.");
        }

        user.Username = username;
        user.IsActive = isActive;
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        await SaveChangesAsync(cancellationToken);

        return ToResponse(user, user.Employee);
    }

    public async Task<UserResponse> UpdateStatusAsync(
        Guid userId,
        Guid? actorUserId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        User user = await userRepository.FindByIdWithEmployeeAsync(userId, cancellationToken)
            ?? throw new UserNotFoundException("La cuenta de acceso no existe.");
        if (actorUserId == user.Id && !isActive)
        {
            throw new UserSelfDeactivationException(
                "No puedes desactivar tu propia cuenta de acceso.");
        }

        user.IsActive = isActive;
        await SaveChangesAsync(cancellationToken);

        return ToResponse(user, user.Employee);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        User user = await userRepository.FindByIdWithEmployeeAsync(userId, cancellationToken)
            ?? throw new UserNotFoundException("La cuenta de acceso no existe.");
        if (actorUserId == user.Id)
        {
            throw new UserSelfRemovalException(
                "No puedes eliminar tu propia cuenta de acceso.");
        }

        userRepository.Remove(user);
        await SaveChangesAsync(cancellationToken);
    }

    private static bool RequireIsActive(bool? isActive) =>
        isActive
            ?? throw new UserStatusRequiredException("El estado de la cuenta es obligatorio.");

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await userRepository.SaveChangesAsync(cancellationToken);
        }
        catch (UserUpdateConflictException exception)
        {
            throw new UserConcurrencyConflictException(
                "La cuenta fue modificada por otro usuario. Recarga e intenta nuevamente.",
                exception);
        }
        catch (UserUsernameUniqueViolationException exception)
        {
            throw new UserUsernameConflictException(
                "Ya existe una cuenta con ese nombre de usuario.",
                exception);
        }
        catch (UserEmployeeUniqueViolationException exception)
        {
            throw new UserEmployeeAccountConflictException(
                "El empleado ya tiene una cuenta de acceso.",
                exception);
        }
    }

    private static UserResponse ToResponse(User user, Employee employee) =>
        new(
            user.Id,
            employee.Id,
            $"{employee.FirstName} {employee.LastName}",
            employee.Role.ToString(),
            user.Username,
            user.IsActive,
            user.LastLoginAt);
}
