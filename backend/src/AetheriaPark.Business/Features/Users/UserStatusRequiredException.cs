namespace AetheriaPark.Business.Features.Users;

public sealed class UserStatusRequiredException : Exception
{
    public UserStatusRequiredException()
    {
    }

    public UserStatusRequiredException(string message)
        : base(message)
    {
    }

    public UserStatusRequiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
