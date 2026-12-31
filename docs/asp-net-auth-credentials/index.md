# ASP.NET Auth Credentials

Adds username or email and password authentication to ASP.NET Core APIs, storing users, refresh-token sessions, password reset tokens, email verification tokens, and TOTP enrolments in the application's own Entity Framework Core context.

Use this package when an API needs first-party accounts instead of an external provider such as Discord or Google. It owns the credential side of that: verifying passwords, rotating refresh sessions, locking accounts after repeated failures, running the forgot-password flow, confirming email addresses, and enrolling a second factor. Issuing and validating the access token itself is left to [ASP.NET Auth](/asp-net-auth/), which this package builds on.

Adopting it means deriving a context from [`AuthDbContext<TUser>`](./types/auth-db-context), generating a migration for its tables, and one registration next to [`AddAuth`](/asp-net-auth/extensions/add-auth). Application code depends on small service contracts rather than one aggregate, so a controller only takes the part of the surface it uses, and every credential failure surfaces as a typed exception that becomes a standardized HTTP error with its text resolved per language.

## Categories

- [Configuration](./configuration) &mdash; session lifetime ceiling, password reset and email verification lifetimes, lockout policy, and two-factor policy.
- [Exceptions](./exceptions) &mdash; every credential failure, with the status code and `error` value it becomes.
- [Localization](./localization) &mdash; the `auth` and `passwords` message files those failures resolve through.
- [Extensions](./extensions/add-auth-credentials) &mdash; service registration against the application's context and user entity.
- [Requests](./requests/login-request) &mdash; request models for login, registration, password, and email verification flows.
- [Results](./results/auth-login-result) &mdash; what a credential flow returns when it opens a session, stops at a second factor, or begins an enrolment.
- [Services](./services/auth-user-service) &mdash; dependency-injection contracts for login, session, password, email address, and two-factor operations.
- [Utilities](./utilities/token-hasher) &mdash; the digest every stored token is matched by.
- [Types](./types/auth-db-context) &mdash; the base context and the entities it maps.

## Quick Example

::: danger
`result.User` is the database entity. Never return it from an endpoint: it serializes with the password hash, the surrogate key, and any loaded sessions. Map it to a DTO that exposes only the fields the client needs, as the example does with `DisplayName`.
:::

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Auth;
using Microsoft.EntityFrameworkCore;
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.Auth.Credentials;
using AlmightyShogun.AspNet.RequestValidation;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAuth(builder.Configuration)
    .AddAspNetValidation()
    .AddDbContext<AppDbContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("Default")))
    .AddAuthCredentials<AppDbContext, AppUser>(builder.Configuration)
    .AddExceptionHandling();

WebApplication app = builder.Build();

app.UseHttpErrorResponses();
app.UseAspNetValidation();
```

```csharp [AuthController.cs]
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

[ApiController]
[Route("auth")]
public sealed class AuthController(IAuthUserService<AppUser> authUsers) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        AuthLoginResult<AppUser> result = await authUsers.LoginAsync(request, HttpContext);

        if (result.RequiresTwoFactor)
            return Accepted(new { challenge = result.Challenge });

        Response.SetRefreshTokenCookie(result.Session.RefreshToken, 30);

        return Ok(new { accessToken = result.Session.AccessToken, displayName = result.User.DisplayName });
    }

    [HttpPost("login/two-factor")]
    public async Task<IActionResult> CompleteTwoFactorLogin(CompleteTwoFactorLoginRequest request)
    {
        AuthSessionResult<AppUser> result = await authUsers.CompleteTwoFactorLoginAsync(request, HttpContext);

        Response.SetRefreshTokenCookie(result.RefreshToken, 30);

        return Ok(new { accessToken = result.AccessToken, displayName = result.User.DisplayName });
    }
}
```

```csharp [AppDbContext.cs]
using Microsoft.EntityFrameworkCore;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : AuthDbContext<AppUser>(options);
```

```csharp [AppUser.cs]
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class AppUser : AuthUser
{
    public string DisplayName { get; set; } = string.Empty;
}
```

:::
