namespace AetheriaPark.Business.Features.Users;

public sealed class UserEmployeeNotFoundException : Exception
{
    public UserEmployeeNotFoundException()
    {
    }

    public UserEmployeeNotFoundException(string message)
        : base(message)
    {
    }

    public UserEmployeeNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
