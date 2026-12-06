namespace AetheriaPark.Data.Features.Employees;

public interface IEmployeeRepository
{
    Task<Employee?> FindByIdAsync(Guid employeeId, CancellationToken cancellationToken);

    Task<Employee?> FindByIdWithRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<List<Employee>> GetPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<int> CountAsync(CancellationToken cancellationToken);

    Task<List<Employee>> GetAvailableForAccountAsync(
        CancellationToken cancellationToken);

    Task<List<EmployeeRide>> GetActiveRideAssignmentsAsync(
        Guid employeeId,
        CancellationToken cancellationToken);

    Task<bool> ExistsByDocumentAsync(
        string documentNumber,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken);

    Task<bool> ExistsByEmailAsync(
        string email,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken);

    Task AddAsync(Employee employee, CancellationToken cancellationToken);

    Task AddRideAssignmentAsync(
        EmployeeRide assignment,
        CancellationToken cancellationToken);

    void RemoveRideAssignment(EmployeeRide assignment);

    Task RevokeLinkedUserAsync(Guid employeeId, CancellationToken cancellationToken);

    void Remove(Employee employee);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
