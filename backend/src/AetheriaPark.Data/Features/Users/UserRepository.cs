using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AetheriaPark.Data.Features.Users;

public sealed class UserRepository(AetheriaParkDbContext dbContext) : IUserRepository
{
    public Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken) =>
        dbContext.Users
            .Include(user => user.Employee)
            .SingleOrDefaultAsync(user => user.Username == username, cancellationToken);

    public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken) =>
        dbContext.Users.AnyAsync(user => user.Username == username, cancellationToken);

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        _ = dbContext.Users.Add(user);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
