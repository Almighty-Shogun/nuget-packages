---
params:
    - name: configuration
      description: The application configuration the optional `AuthCredentials` section is bound from, to [`AuthCredentialsOptions`](../configuration). Pass `builder.Configuration`.
      type: IConfiguration

    - name: registerExceptionHandler
      description: Whether to add the handler that turns the package's [exceptions](../exceptions) into standardized error responses. Pass `false` to answer them with a handler of your own.
      type: bool
      default: 'true'

returns: The same `IServiceCollection` instance with the credential authentication services registered.
---

# AddAuthCredentials

Registers [`IAuthUserService<TUser>`](../services/auth-user-service), [`IAuthSessionService<TUser>`](../services/auth-session-service), [`IAuthPasswordService`](../services/auth-password-service), [`IAuthEmailService`](../services/auth-email-service), and [`IAuthTwoFactorService<TUser>`](../services/auth-two-factor-service) as scoped services, together with an [`AuthDbContext<TUser>`](../types/auth-db-context) that resolves to the `TDbContext` the application registers itself, so credential data lives in the application's own database. The services depend on [`AddAuth`](/asp-net-auth/extensions/add-auth): they read [`AuthOptions`](/asp-net-auth/configuration), resolve the current application through [`IAppHostResolver`](/asp-net-auth/services/app-host-resolver), and mint access tokens through [`IAuthTokenGenerator`](/asp-net-auth/services/auth-token-generator).

## Usage

::: warning
Call `AddAuth` and `AddAuthCredentials` before [`AddExceptionHandling`](/asp-net-core/extensions/add-exception-handling). Its fallback handler answers every exception still unhandled when it runs with a `500`, so a handler registered after it never sees the credential exceptions.
:::

```csharp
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
```

## Database access

The services read and write through short-lived instances of `TDbContext` of their own, created from the scope's services, so a context registered with `AddDbContext` or `AddDbContextPool` works without any change to the application's code or setup. A package call never saves the pending changes of the application's context: the users the services return are still tracked by that context, while sessions, lockouts, tokens, challenges, and enrolments are never tracked there. Every transaction a service runs goes through the context's execution strategy, so a retrying strategy such as `EnableRetryOnFailure` is supported and replays the whole operation on a fresh instance.

Every method of these services throws `InvalidOperationException` at once, with the message "Commit or roll back the open transaction before calling `MethodName`.", when the application's context has a transaction open or the call runs inside an ambient `TransactionScope`, because the package's writes could not take part in that transaction.

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddAuthCredentials<TDbContext, TUser>(
    IConfiguration configuration,
    bool registerExceptionHandler = true
) where TDbContext : AuthDbContext<TUser> where TUser : AuthUser;
```
