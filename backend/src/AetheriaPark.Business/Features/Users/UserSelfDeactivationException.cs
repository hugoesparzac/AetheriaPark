namespace AetheriaPark.Business.Features.Users;

public sealed class UserSelfDeactivationException : Exception
{
    public UserSelfDeactivationException()
    {
    }

    public UserSelfDeactivationException(string message)
        : base(message)
    {
    }

    public UserSelfDeactivationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
