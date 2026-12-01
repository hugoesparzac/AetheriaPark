namespace AetheriaPark.Business.Features.Employees;

public sealed class EmployeeSelfDemotionException : Exception
{
    public EmployeeSelfDemotionException()
    {
    }

    public EmployeeSelfDemotionException(string message)
        : base(message)
    {
    }

    public EmployeeSelfDemotionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
