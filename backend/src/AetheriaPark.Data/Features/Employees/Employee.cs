namespace AetheriaPark.Data.Features.Employees;

public sealed class Employee
{
    public Guid Id { get; init; }

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public EmployeeRole Role { get; init; }
}
