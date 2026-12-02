using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Users;

public sealed class UserRepository(AetheriaParkDbContext dbContext) : IUserRepository
{
    public Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        string pattern = EscapeLikePattern(username.Trim());
        return dbContext.Users
            .Include(user => user.Employee)
            .SingleOrDefaultAsync(
                user => EF.Functions.ILike(user.Username, pattern, "\\"),
                cancellationToken);
    }

    public Task<User?> FindByIdWithEmployeeAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.Users
            .Include(user => user.Employee)
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<List<User>> GetAllAsync(CancellationToken cancellationToken) =>
        dbContext.Users
            .AsNoTracking()
            .Include(user => user.Employee)
            .OrderBy(user => user.Employee.LastName)
            .ThenBy(user => user.Employee.FirstName)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByUsernameAsync(
        string username,
        Guid? excludeUserId,
        CancellationToken cancellationToken)
    {
        string pattern = EscapeLikePattern(username.Trim());
        return dbContext.Users.AnyAsync(
            user => EF.Functions.ILike(user.Username, pattern, "\\")
                && (excludeUserId == null || user.Id != excludeUserId),
            cancellationToken);
    }

    public Task<bool> ExistsByEmployeeIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.Users.AnyAsync(
            user => user.EmployeeId == employeeId,
            cancellationToken);

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        _ = dbContext.Users.Add(user);
        return Task.CompletedTask;
    }

    public void Remove(User user) => _ = dbContext.Users.Remove(user);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
