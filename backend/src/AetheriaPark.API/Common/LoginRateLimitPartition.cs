using Microsoft.AspNetCore.Http;

namespace AetheriaPark.API.Common;

public static class LoginRateLimitPartition
{
    public static string GetKey(HttpContext context)
    {
        string? remoteIp = context.Connection.RemoteIpAddress?.ToString();
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            return remoteIp;
        }

        return string.IsNullOrWhiteSpace(context.Connection.Id)
            ? "unknown"
            : context.Connection.Id;
    }
}
