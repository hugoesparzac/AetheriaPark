namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeEmailConflictException : Exception
{
    public EmployeeEmailConflictException()
    {
    }

    public EmployeeEmailConflictException(string message)
        : base(message)
    {
    }

    public EmployeeEmailConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
