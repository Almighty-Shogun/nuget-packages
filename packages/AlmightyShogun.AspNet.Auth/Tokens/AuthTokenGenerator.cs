using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AlmightyShogun.AspNet.Auth;

/// <summary>
/// Generates signed JWT access tokens.
/// </summary>
///
/// <param name="authOptions">The authentication options.</param>
/// <param name="appHostResolver">The application host resolver.</param>
/// <param name="timeProvider">The time provider for the issue and expiry times.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AuthTokenGenerator(
    IOptions<AuthOptions> authOptions,
    IAppHostResolver appHostResolver,
    TimeProvider timeProvider
) : IAuthTokenGenerator
{
    /// <summary>
    /// The credentials used to sign tokens.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly SigningCredentials _signingCredentials = new(
        AuthSigningKey.Create(authOptions.Value.Secret),
        SecurityAlgorithms.HmacSha256
    );

    /// <summary>
    /// The handler used to generate JWTs.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly JsonWebTokenHandler _tokenHandler = new();

    /// <inheritdoc />
    public AuthToken Generate(IEnumerable<Claim> claims, string? audience = null)
    {
        AuthOptions options = authOptions.Value;
        DateTimeOffset issuedAt = timeProvider.GetUtcNow();
        DateTimeOffset expiresAt = issuedAt.AddMinutes(options.AccessTokenMinutes);

        string resolvedAudience = audience ?? (options.IsScoped() ? appHostResolver.Resolve() : null)
            ?? options.DefaultApp
            ?? throw new InvalidOperationException(
                "No audience could be resolved. Configure Auth:DefaultApp or a matching Auth:Hosts entry."
            );

        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = options.Issuer,
            Audience = resolvedAudience,
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = _signingCredentials,
            Subject = new ClaimsIdentity(claims)
        };

        return new AuthToken
        {
            Token = _tokenHandler.CreateToken(descriptor),
            ExpiresAt = expiresAt
        };
    }
}
