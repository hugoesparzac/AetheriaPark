using AetheriaPark.Business.Common;

namespace AetheriaPark.API.Common;

public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId
    {
        get
        {
            string? value = httpContextAccessor.HttpContext?.User.FindFirst("userId")?.Value;
            return Guid.TryParse(value, out Guid userId) ? userId : null;
        }
    }
}
