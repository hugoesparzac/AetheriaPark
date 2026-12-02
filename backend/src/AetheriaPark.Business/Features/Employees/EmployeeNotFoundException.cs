namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeNotFoundException : Exception
{
    public EmployeeNotFoundException()
    {
    }

    public EmployeeNotFoundException(string message)
        : base(message)
    {
    }

    public EmployeeNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
