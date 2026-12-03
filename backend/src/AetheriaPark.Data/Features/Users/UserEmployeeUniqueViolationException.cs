namespace AetheriaPark.Data.Features.Users;

public sealed class UserEmployeeUniqueViolationException : Exception
{
    public UserEmployeeUniqueViolationException()
    {
    }

    public UserEmployeeUniqueViolationException(string message)
        : base(message)
    {
    }

    public UserEmployeeUniqueViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
