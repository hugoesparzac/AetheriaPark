using AetheriaPark.Data.Features.Employees;
using AetheriaPark.Data.Features.Users;
using Microsoft.Extensions.Options;

namespace AetheriaPark.Business.Features.Auth;

public sealed class BootstrapAdminSeeder(
    IUserRepository userRepository,
    IOptions<BootstrapAdminOptions> options)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        BootstrapAdminOptions admin = options.Value;
        if (string.IsNullOrWhiteSpace(admin.Username) || string.IsNullOrWhiteSpace(admin.Password))
        {
            throw new InvalidOperationException("Bootstrap admin credentials are not configured.");
        }

        if (await userRepository.ExistsByUsernameAsync(
            admin.Username,
            excludeUserId: null,
            cancellationToken))
        {
            return;
        }

        Employee employee = new()
        {
            Id = Guid.CreateVersion7(),
            FirstName = admin.FirstName,
            LastName = admin.LastName,
            DocumentNumber = admin.DocumentNumber,
            Email = admin.Email,
            Phone = admin.Phone,
            Role = EmployeeRole.Admin,
        };
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employee.Id,
            Employee = employee,
            Username = admin.Username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(admin.Password),
            IsActive = true,
        };

        await userRepository.AddAsync(user, cancellationToken);
        await userRepository.SaveChangesAsync(cancellationToken);
    }
}
