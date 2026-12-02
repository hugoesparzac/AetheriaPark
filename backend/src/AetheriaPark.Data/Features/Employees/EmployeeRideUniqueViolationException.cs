namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeRideUniqueViolationException : Exception
{
    public EmployeeRideUniqueViolationException()
    {
    }

    public EmployeeRideUniqueViolationException(string message)
        : base(message)
    {
    }

    public EmployeeRideUniqueViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
