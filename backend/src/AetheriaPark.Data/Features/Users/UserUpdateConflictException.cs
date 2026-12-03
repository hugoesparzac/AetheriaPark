namespace AetheriaPark.Data.Features.Users;

public sealed class UserUpdateConflictException : Exception
{
    public UserUpdateConflictException()
    {
    }

    public UserUpdateConflictException(string message)
        : base(message)
    {
    }

    public UserUpdateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
