namespace AetheriaPark.Data.Features.Users;

public interface IUserRepository
{
    Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
