namespace AetheriaPark.Data.Features.Employees;

public interface IEmployeeRepository
{
    Task<bool> ExistsByDocumentAsync(
        string documentNumber,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken);

    Task<bool> ExistsByEmailAsync(
        string email,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken);

    Task AddAsync(Employee employee, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
