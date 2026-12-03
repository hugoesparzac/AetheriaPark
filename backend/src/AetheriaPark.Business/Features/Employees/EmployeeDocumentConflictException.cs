namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeDocumentConflictException : Exception
{
    public EmployeeDocumentConflictException()
    {
    }

    public EmployeeDocumentConflictException(string message)
        : base(message)
    {
    }

    public EmployeeDocumentConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
