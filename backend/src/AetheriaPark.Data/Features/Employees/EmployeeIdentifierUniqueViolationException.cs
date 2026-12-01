namespace AetheriaPark.Data.Features.Employees;

public sealed class EmployeeIdentifierUniqueViolationException : Exception
{
    public EmployeeIdentifierUniqueViolationException()
    {
    }

    public EmployeeIdentifierUniqueViolationException(string message)
        : base(message)
    {
    }

    public EmployeeIdentifierUniqueViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public EmployeeIdentifierUniqueViolationException(
        EmployeeUniqueField field,
        string message,
        Exception innerException)
        : base(message, innerException)
    {
        Field = field;
    }

    public EmployeeUniqueField Field { get; }
}
