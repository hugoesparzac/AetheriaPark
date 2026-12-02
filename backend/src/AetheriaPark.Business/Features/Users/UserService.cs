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
            IsActive = request.IsActive,
        };

        await userRepository.AddAsync(user, cancellationToken);
        await userRepository.SaveChangesAsync(cancellationToken);

        return ToResponse(user, employee);
    }

    public async Task<UserResponse> UpdateAsync(
        Guid userId,
        Guid? actorUserId,
        UserUpdateRequest request,
        CancellationToken cancellationToken)
    {
        User user = await userRepository.FindByIdWithEmployeeAsync(userId, cancellationToken)
            ?? throw new UserNotFoundException("La cuenta de acceso no existe.");

        string username = request.Username.Trim();
        if (await userRepository.ExistsByUsernameAsync(username, user.Id, cancellationToken))
        {
            throw new UserUsernameConflictException(
                "Ya existe una cuenta con ese nombre de usuario.");
        }

        user.Username = username;
        user.IsActive = request.IsActive;
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        await userRepository.SaveChangesAsync(cancellationToken);

        return ToResponse(user, user.Employee);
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
