namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeRideAssignmentException : Exception
{
    public EmployeeRideAssignmentException()
    {
    }

    public EmployeeRideAssignmentException(string message)
        : base(message)
    {
    }

    public EmployeeRideAssignmentException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
