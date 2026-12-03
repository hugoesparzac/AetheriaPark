using AetheriaPark.Data.Common;

namespace AetheriaPark.Business.Common;

public sealed class CurrentUserAuditActorAccessor(ICurrentUser currentUser) : IAuditActorAccessor
{
    public Guid? UserId => currentUser.UserId;
}
