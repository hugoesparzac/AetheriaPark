namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeUpdateConflictException : Exception
{
    public EmployeeUpdateConflictException()
    {
    }

    public EmployeeUpdateConflictException(string message)
        : base(message)
    {
    }

    public EmployeeUpdateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
