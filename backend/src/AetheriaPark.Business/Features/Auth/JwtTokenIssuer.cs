using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AetheriaPark.Business.Features.Auth;

public sealed class JwtTokenIssuer(JwtOptions options)
{
    public string CreateToken(AuthenticatedUser user)
    {
        SymmetricSecurityKey signingKey = new(Encoding.UTF8.GetBytes(options.SigningKey));
        SigningCredentials credentials = new(signingKey, SecurityAlgorithms.HmacSha256);
        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", user.EmployeeId.ToString()),
                new Claim("name", user.EmployeeName),
                new Claim("role", user.Role.ToString()),
                new Claim("userId", user.UserId.ToString()),
            ]),
            Expires = DateTime.UtcNow.AddHours(8),
            SigningCredentials = credentials,
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
