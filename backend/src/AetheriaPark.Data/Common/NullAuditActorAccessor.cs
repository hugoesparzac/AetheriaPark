namespace AetheriaPark.Data.Common;

public sealed class NullAuditActorAccessor : IAuditActorAccessor
{
    public Guid? UserId => null;
}
