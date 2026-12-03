using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.Business.Features.Auth;

public sealed class AuthenticationService(IUserRepository userRepository)
{
    private static readonly string _dummyPasswordHash =
        BCrypt.Net.BCrypt.HashPassword("not-a-real-password");

    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken)
    {
        User? user = await userRepository.FindByUsernameAsync(username, cancellationToken);
        string passwordHash = user?.PasswordHash ?? _dummyPasswordHash;
        bool passwordMatches = BCrypt.Net.BCrypt.Verify(password, passwordHash);

        if (user is null || !user.IsActive || !passwordMatches)
        {
            return null;
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        try
        {
            await userRepository.SaveChangesAsync(cancellationToken);
        }
        catch (UserUpdateConflictException)
        {
            // Authentication remains valid; the last-login timestamp is best effort.
        }

        return new AuthenticatedUser(
            user.EmployeeId,
            $"{user.Employee.FirstName} {user.Employee.LastName}",
            user.Employee.Role,
            user.Id);
    }
}
