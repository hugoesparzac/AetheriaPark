using AetheriaPark.Data.Features.Users;

namespace AetheriaPark.Business.Features.Auth;

public sealed class SessionValidator(IUserRepository userRepository)
{
    public async Task<AuthenticatedUser?> ValidateAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        UserSession? session = await userRepository.FindSessionByIdAsync(
            userId,
            cancellationToken);
        if (session is null)
        {
            return null;
        }

        return new AuthenticatedUser(
            session.EmployeeId,
            session.EmployeeName,
            session.Role,
            session.UserId);
    }
}
