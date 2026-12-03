using AetheriaPark.Business.Features.Auth;
using AetheriaPark.Data.Features.Employees;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AetheriaPark.UnitTests.Features.Auth;

public sealed class JwtTokenIssuerTests
{
    [Fact]
    public void CreateToken_IssuesAdminRoleClaim_FromEmployeeRole()
    {
        // Arrange
        JwtTokenIssuer issuer = new(new JwtOptions
        {
            Issuer = "AetheriaPark",
            Audience = "AetheriaParkPortal",
            SigningKey = new string('k', 32),
        });
        AuthenticatedUser user = new(
            Guid.CreateVersion7(),
            "Ada Lovelace",
            EmployeeRole.Admin,
            Guid.CreateVersion7());

        // Act
        string token = issuer.CreateToken(user);

        // Assert
        JsonWebToken jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        Assert.Equal("Admin", jwt.Claims.Single(claim => claim.Type == "role").Value);
    }
}
