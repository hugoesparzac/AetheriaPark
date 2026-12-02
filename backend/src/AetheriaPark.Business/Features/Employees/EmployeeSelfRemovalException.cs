namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeSelfRemovalException : Exception
{
    public EmployeeSelfRemovalException()
    {
    }

    public EmployeeSelfRemovalException(string message)
        : base(message)
    {
    }

    public EmployeeSelfRemovalException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
