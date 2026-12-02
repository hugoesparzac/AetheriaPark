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
