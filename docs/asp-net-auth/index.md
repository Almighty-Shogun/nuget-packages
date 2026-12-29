# ASP.NET Auth

Adds the authentication pieces commonly needed by ASP.NET Core APIs in this package family. It wires JWT bearer authentication, binds the `Auth` configuration section, validates token issuer, signing key, lifetime, and configured audiences, and, when `Hosts` maps request hosts to apps, refuses a token issued for an app other than the one the request host resolves to.

Use this package when an API should accept JWT access tokens, store refresh tokens in a consistent cookie, and protect controllers or actions with permission attributes. The application decides who gets a token and which claims it carries, while signing and validation, cookie names, cookie helpers, host-to-app resolution, and permission policy registration are handled here.

Adopting it is one registration next to the standardized error responses of [ASP.NET Core](/asp-net-core/), an `Auth` section in `appsettings.json`, and a message file for the package's errors.

## Categories

- [Configuration](./configuration) &mdash; the `Auth` section the package binds and validates at startup.
- [Exceptions](./exceptions) &mdash; what the package throws, and the response each one becomes.
- [Localization](./localization) &mdash; the message file those responses are worded from.
- [Extensions](./extensions/add-auth) &mdash; startup, request, response, and claims-principal extension methods.
- [Attributes](./attributes/auth-permission-attribute) &mdash; endpoint metadata for permission authorization.
- [Services](./services/app-host-resolver) &mdash; host resolution and access token generation.
- [Records](./records/auth-token) &mdash; the minted token and its expiry.
- [Constants](./constants/auth-claim-types) &mdash; the claim types, policy naming, and cookie names the package reads and writes.

## Quick Example

::: code-group

```csharp [Program.cs]
using System.Security.Claims;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Localization;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAuth(builder.Configuration)
    .AddExceptionHandling();

WebApplication app = builder.Build();

app.UseHttpErrorResponses();

app.MapGet("/orders", [AuthPermission("orders.read")] (ClaimsPrincipal user) => Results.Ok(user.GetCurrentUserId()));
```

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
            new Claim(AuthClaimTypes.Permission, "orders.read")
        ]);

        return Ok(token);
    }
}
```

```json [appsettings.json]
{
    "Auth": {
        "Issuer": "https://auth.example.com",
        "Secret": "replace-with-a-secret-of-at-least-32-bytes",
        "DefaultApp": "api"
    }
}
```

:::
