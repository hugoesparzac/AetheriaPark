namespace AetheriaPark.Business.Features.Users;

public sealed class UserConcurrencyConflictException : Exception
{
    public UserConcurrencyConflictException()
    {
    }

    public UserConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public UserConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
