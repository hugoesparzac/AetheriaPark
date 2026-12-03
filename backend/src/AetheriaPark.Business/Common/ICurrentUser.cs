namespace AetheriaPark.Business.Common;

public interface ICurrentUser
{
    Guid? UserId { get; }
}
