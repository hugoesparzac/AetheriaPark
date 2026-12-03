namespace AetheriaPark.Business.Features.Users;

public sealed class UserEmployeeAccountConflictException : Exception
{
    public UserEmployeeAccountConflictException()
    {
    }

    public UserEmployeeAccountConflictException(string message)
        : base(message)
    {
    }

    public UserEmployeeAccountConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
