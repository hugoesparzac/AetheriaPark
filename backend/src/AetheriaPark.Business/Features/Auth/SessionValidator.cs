using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.Business.Features.Auth;

public sealed class SessionValidator(IUserRepository userRepository)
{
    public async Task<AuthenticatedUser?> ValidateAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        User? user = await userRepository.FindByIdWithEmployeeAsync(
            userId,
            cancellationToken);
        if (user is null
            || !user.IsActive
            || user.Employee is null
            || user.Employee.DeletedAt is not null)
        {
            return null;
        }

        return new AuthenticatedUser(
            user.EmployeeId,
            $"{user.Employee.FirstName} {user.Employee.LastName}",
            user.Employee.Role,
            user.Id);
    }
}
