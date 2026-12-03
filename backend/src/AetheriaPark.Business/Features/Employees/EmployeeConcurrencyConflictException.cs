namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeConcurrencyConflictException : Exception
{
    public EmployeeConcurrencyConflictException()
    {
    }

    public EmployeeConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public EmployeeConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
