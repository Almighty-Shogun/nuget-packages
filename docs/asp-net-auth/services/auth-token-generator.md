# AuthTokenGenerator

Mints access tokens signed with HMAC-SHA256 from the configured issuer, secret, and lifetime, with the caller supplying the claims so no user model is baked into the package. Application code depends on `IAuthTokenGenerator`. The generator adds the audience itself, from the request host when host scoping is active and from `DefaultApp` otherwise, and an explicit audience overrides both, which a background job minting a token outside a request needs.

## Generate

Creates a signed token carrying the supplied claims, plus the resolved audience, issuer, and its issue, not-before, and expiry times, the expiry [`AccessTokenMinutes`](../configuration) after the current time of the registered `TimeProvider`. Incoming tokens are validated against the system clock, so a `TimeProvider` that is not the system clock mints tokens whose lifetime is checked against a different time.

With host scoping active the audience comes from the current request, so minting from an unmapped host, or outside a request entirely, throws [`UnknownAppException`](../exceptions#unknownappexception) unless an audience is passed. An explicit audience is not checked against the configured ones, so a token minted for an audience this API does not list is refused when it comes back. Grant multiple permissions by adding multiple `permission` claims, not one comma-separated claim.

::: code-group

```csharp [SessionsController.cs]
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;

[ApiController]
[Route("sessions")]
public sealed class SessionsController(IAuthTokenGenerator tokenGenerator) : ControllerBase
{
    [HttpPost]
    public IActionResult Create(Guid identifier)
    {
        AuthToken token = tokenGenerator.Generate([
            new Claim(AuthClaimTypes.UserId, identifier.ToString()),
            new Claim(AuthClaimTypes.Permission, "users.read"),
            new Claim(AuthClaimTypes.Permission, "orders.read")
        ]);

        return Ok(new { token.Token, token.ExpiresAt });
    }
}
```

```csharp [AdminTokenIssuer.cs]
using System.Security.Claims;
using AlmightyShogun.AspNet.Auth;

public sealed class AdminTokenIssuer(IAuthTokenGenerator tokenGenerator)
{
    public AuthToken Issue(Guid identifier) => tokenGenerator.Generate([new Claim(AuthClaimTypes.UserId, identifier.ToString())], "admin");
}
```

:::

### Type signature

```csharp
public AuthToken Generate(IEnumerable<Claim> claims, string? audience = null);
```
