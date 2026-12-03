namespace AetheriaPark.Data.Features.Users;

public sealed class UserUsernameUniqueViolationException : Exception
{
    public UserUsernameUniqueViolationException()
    {
    }

    public UserUsernameUniqueViolationException(string message)
        : base(message)
    {
    }

    public UserUsernameUniqueViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
