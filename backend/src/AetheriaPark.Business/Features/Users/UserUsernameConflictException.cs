namespace AetheriaPark.Business.Features.Users;

public sealed class UserUsernameConflictException : Exception
{
    public UserUsernameConflictException()
    {
    }

    public UserUsernameConflictException(string message)
        : base(message)
    {
    }

    public UserUsernameConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
