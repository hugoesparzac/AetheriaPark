using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.Business.Features.Auth;

public sealed class AuthenticationService(IUserRepository userRepository)
{
    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken)
    {
        User? user = await userRepository.FindByUsernameAsync(username, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            return null;
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        await userRepository.SaveChangesAsync(cancellationToken);

        return new AuthenticatedUser(
            user.EmployeeId,
            $"{user.Employee.FirstName} {user.Employee.LastName}",
            user.Employee.Role);
    }
}
