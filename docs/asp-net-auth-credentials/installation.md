# Installation

Install `AlmightyShogun.AspNet.Auth.Credentials` in the ASP.NET Core API that owns credential users, sessions, and password reset tokens. The application supplies an EF Core context derived from [`AuthDbContext<TUser>`](./types/auth-db-context), so credential data lives in the same database and the same migrations as the rest of the domain. The package targets `net11.0` and ships no migrations, so every credential table and index is created by a migration you generate against that context, and a new one is needed whenever the package adds to the model, such as the nullable, uniquely indexed `UserSession.TokenKey` column of at most 64 characters, the index on `UserSession.PreviousRefreshTokenHash`, and the `UserTwoFactor.FailedAttempts` column (`int`, not null, default `0`) and nullable `UserTwoFactor.BlockedUntil` column.

```sh
dotnet add package AlmightyShogun.AspNet.Auth.Credentials
```

## Dependencies

### Framework references

- `Microsoft.AspNetCore.App` &mdash; supplies the HTTP abstractions, dependency injection, Identity password hashing, data protection, and WebUtilities APIs the package builds on.

### Package references

- `Microsoft.EntityFrameworkCore` `11.0.1` &mdash; supplies the base `DbContext`, model building, and query APIs used for users, sessions, tokens, and two-factor enrolments.
- `Microsoft.EntityFrameworkCore.Relational` `11.0.1` &mdash; supplies the explicit transactions the credential flows run in, including the serializable one that issues a password reset token. It arrives with any relational provider anyway.
- `Otp.NET` `1.4.1` &mdash; generates and verifies the TOTP codes behind [`IAuthTwoFactorService<TUser>`](./services/auth-two-factor-service).

### Project references

- `AlmightyShogun.Utils` &mdash; supplies the validated configuration binding the `AuthCredentials` section is bound with, which checks its ranges at startup.
- `AlmightyShogun.AspNet.Auth` &mdash; supplies [`AuthOptions`](/asp-net-auth/configuration), [`IAppHostResolver`](/asp-net-auth/services/app-host-resolver), the token generator, and the refresh-token cookie helpers.
- `AlmightyShogun.AspNet.Core` &mdash; supplies [`ClientContext`](/asp-net-core/records/client-context), User-Agent parsing, and the [`IExceptionMapper`](/asp-net-core/types/exception-mapper) contract this package's exceptions map through.
- `AlmightyShogun.AspNet.Localization` &mdash; resolves the message on each failure from the `auth` and `passwords` files described in [Localization](./localization).
- `AlmightyShogun.AspNet.RequestValidation` &mdash; supplies the `[Required]`, `[Email]`, `[Min]`, `[PasswordSecure]`, and `[SameAs]` rules carried by the [request models](./requests/login-request).

## Startup Registration

[`AddAuth`](/asp-net-auth/extensions/add-auth) binds the token settings and the app resolver that credential flows read; [`AddAuthCredentials`](./extensions/add-auth-credentials) maps your context onto the package base context and registers the credential services against your user entity.

::: warning
Call `AddAuth` and `AddAuthCredentials` before [`AddExceptionHandling`](/asp-net-core/extensions/add-exception-handling). Its fallback handler answers every exception still unhandled when it runs with a `500`, so a handler registered after it never sees the auth and credential exceptions.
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

```csharp [AppDbContext.cs]
using Microsoft.EntityFrameworkCore;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : AuthDbContext<AppUser>(options);
```

```csharp [AppUser.cs]
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class AppUser : AuthUser;
```

:::

## Data protection keys

Two-factor secrets are encrypted with ASP.NET Core data protection before they are stored. The default key ring lives on the local machine, so an application running on more than one host, or in a container without a persisted key directory, must configure a shared key store before anyone enrols. Losing the keys makes every stored secret unreadable and forces every enrolled user to set up their authenticator again.
