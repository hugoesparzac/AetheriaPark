namespace AetheriaPark.Business.Features.Users;

public sealed class UserSelfRemovalException : Exception
{
    public UserSelfRemovalException()
    {
    }

    public UserSelfRemovalException(string message)
        : base(message)
    {
    }

    public UserSelfRemovalException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
