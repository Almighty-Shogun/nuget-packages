using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AlmightyShogun.AspNet.Auth.Tests;

// Mints tokens outside the package, so a test can break one property of an otherwise valid token.
public static class TestTokens
{
    private static readonly JsonWebTokenHandler _tokenHandler = new() { SetDefaultTimesOnTokenCreation = false };

    public static string Create(
        string audience,
        string issuer = TestConfiguration.Issuer,
        string secret = TestConfiguration.Secret,
        DateTime? expires = null,
        params Claim[] claims
    )
    {
        DateTime expiresAt = expires ?? DateTime.UtcNow.AddMinutes(5);

        return _tokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = expiresAt,
            NotBefore = expiresAt.AddHours(-1),
            IssuedAt = expiresAt.AddHours(-1),
            Subject = new ClaimsIdentity(claims),
            SigningCredentials = new SigningCredentials(AuthSigningKey.Create(secret), SecurityAlgorithms.HmacSha256)
        });
    }
}
