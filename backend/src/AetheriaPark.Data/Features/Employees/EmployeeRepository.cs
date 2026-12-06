using AetheriaPark.Data.Features.Users;
using AetheriaPark.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeRepository(AetheriaParkDbContext dbContext) : IEmployeeRepository
{
    public Task<Employee?> FindByIdAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Employees.SingleOrDefaultAsync(
            employee => employee.Id == employeeId,
            cancellationToken);

    public Task<Employee?> FindByIdWithRidesAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.Employees
            .AsNoTracking()
            .Include(employee => employee.RideAssignments)
            .ThenInclude(assignment => assignment.Ride)
            .SingleOrDefaultAsync(
                employee => employee.Id == employeeId,
                cancellationToken);

    public Task<List<Employee>> GetPageAsync(
        int skip,
        int take,
        CancellationToken cancellationToken) =>
        dbContext.Employees
            .AsNoTracking()
            .AsSplitQuery()
            .Include(employee => employee.RideAssignments)
            .ThenInclude(assignment => assignment.Ride)
            .OrderBy(employee => employee.LastName)
            .ThenBy(employee => employee.FirstName)
            .ThenBy(employee => employee.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken) =>
        dbContext.Employees.AsNoTracking().CountAsync(cancellationToken);

    public Task<List<Employee>> GetAvailableForAccountAsync(
        CancellationToken cancellationToken) =>
        dbContext.Employees
            .AsNoTracking()
            .Where(employee => !dbContext.Users.Any(user => user.EmployeeId == employee.Id))
            .OrderBy(employee => employee.LastName)
            .ThenBy(employee => employee.FirstName)
            .ThenBy(employee => employee.Id)
            .ToListAsync(cancellationToken);

    public Task<List<EmployeeRide>> GetActiveRideAssignmentsAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.EmployeeRides
            .Where(assignment => assignment.EmployeeId == employeeId)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByDocumentAsync(
        string documentNumber,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken)
    {
        string pattern = EscapeLikePattern(documentNumber);
        return dbContext.Employees.AnyAsync(
            employee => EF.Functions.ILike(employee.DocumentNumber, pattern, "\\")
                && (excludeEmployeeId == null || employee.Id != excludeEmployeeId),
            cancellationToken);
    }

    public Task<bool> ExistsByEmailAsync(
        string email,
        Guid? excludeEmployeeId,
        CancellationToken cancellationToken)
    {
        string pattern = EscapeLikePattern(email);
        return dbContext.Employees.AnyAsync(
            employee => EF.Functions.ILike(employee.Email, pattern, "\\")
                && (excludeEmployeeId == null || employee.Id != excludeEmployeeId),
            cancellationToken);
    }

    public Task AddAsync(Employee employee, CancellationToken cancellationToken)
    {
        _ = dbContext.Employees.Add(employee);
        return Task.CompletedTask;
    }

    public Task AddRideAssignmentAsync(
        EmployeeRide assignment,
        CancellationToken cancellationToken)
    {
        _ = dbContext.EmployeeRides.Add(assignment);
        return Task.CompletedTask;
    }

    public void RemoveRideAssignment(EmployeeRide assignment) =>
        _ = dbContext.EmployeeRides.Remove(assignment);

    public async Task RevokeLinkedUserAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        User? user = await dbContext.Users.SingleOrDefaultAsync(
            candidate => candidate.EmployeeId == employeeId,
            cancellationToken);
        if (user is not null)
        {
            _ = dbContext.Users.Remove(user);
        }
    }

    public void Remove(Employee employee) => _ = dbContext.Employees.Remove(employee);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new EmployeeUpdateConflictException(
                "The employee was modified by another user.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_employees_document_active",
            })
        {
            throw new EmployeeIdentifierUniqueViolationException(
                EmployeeUniqueField.DocumentNumber,
                "An employee with the same document number already exists.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_employees_email_active",
            })
        {
            throw new EmployeeIdentifierUniqueViolationException(
                EmployeeUniqueField.Email,
                "An employee with the same email already exists.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_employee_rides_employee_ride_active",
            })
        {
            throw new EmployeeRideUniqueViolationException(
                "An active ride assignment already exists for this employee.",
                exception);
        }
    }

    private static string EscapeLikePattern(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
