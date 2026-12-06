using System.Diagnostics.CodeAnalysis;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AetheriaPark.Data.Features.Users;

[SuppressMessage(
    "Globalization",
    "CA1304:Specify CultureInfo",
    Justification = "The expression is translated to PostgreSQL LOWER(username) and compared "
        + "against an invariant-normalized username.")]
[SuppressMessage(
    "Globalization",
    "CA1308:Normalize strings to uppercase",
    Justification = "Usernames are matched case-insensitively with PostgreSQL LOWER(username).")]
[SuppressMessage(
    "Globalization",
    "CA1311:Specify a culture or use an invariant version",
    Justification = "The expression is translated to PostgreSQL LOWER(username) and compared "
        + "against an invariant-normalized username.")]
[SuppressMessage(
    "Performance",
    "CA1862:Prefer using StringComparer to perform a case-insensitive comparison",
    Justification = "The comparison executes in PostgreSQL through LOWER(username) so the "
        + "LOWER(username) partial unique index remains usable.")]
public sealed class UserRepository(AetheriaParkDbContext dbContext) : IUserRepository
{
    public Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        string normalized = NormalizeUsername(username);
        return dbContext.Users
            .Include(user => user.Employee)
            .SingleOrDefaultAsync(
                user => user.Username.ToLower() == normalized,
                cancellationToken);
    }

    public Task<User?> FindByIdWithEmployeeAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.Users
            .Include(user => user.Employee)
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<UserSession?> FindSessionByIdAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId
                && user.IsActive
                && user.Employee.DeletedAt == null)
            .Select(user => new UserSession(
                user.Id,
                user.EmployeeId,
                user.Employee.FirstName + " " + user.Employee.LastName,
                user.Employee.Role))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<List<User>> GetPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        dbContext.Users
            .AsNoTracking()
            .Include(user => user.Employee)
            .OrderBy(user => user.Employee.LastName)
            .ThenBy(user => user.Employee.FirstName)
            .ThenBy(user => user.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking().CountAsync(cancellationToken);

    public Task<bool> ExistsByUsernameAsync(
        string username,
        Guid? excludeUserId,
        CancellationToken cancellationToken)
    {
        string normalized = NormalizeUsername(username);
        return dbContext.Users.AnyAsync(
            user => user.Username.ToLower() == normalized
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

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new UserUpdateConflictException(
                "The user account was modified by another user.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_users_username_active",
            })
        {
            throw new UserUsernameUniqueViolationException(
                "An active account with the same username already exists.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_users_employee_id_active",
            })
        {
            throw new UserEmployeeUniqueViolationException(
                "The employee already has an active account.",
                exception);
        }
    }

    private static string NormalizeUsername(string username) =>
        username.Trim().ToLowerInvariant();
}
