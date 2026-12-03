namespace AetheriaPark.Data.Features.Users;

public interface IUserRepository
{
    Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken);

    Task<User?> FindByIdWithEmployeeAsync(Guid userId, CancellationToken cancellationToken);

    Task<UserSession?> FindSessionByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<List<User>> GetAllAsync(CancellationToken cancellationToken);

    Task<bool> ExistsByUsernameAsync(
        string username,
        Guid? excludeUserId,
        CancellationToken cancellationToken);

    Task<bool> ExistsByEmployeeIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);

    void Remove(User user);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
