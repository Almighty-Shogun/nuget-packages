---
params:
    - name: configuration
      description: Application configuration. The `Auth` section is bound to [`AuthOptions`](../configuration) and validated at startup.
      type: IConfiguration

    - name: registerExceptionHandler
      description: Whether to register the handler that turns this package's [exceptions](../exceptions) into standardized error responses. It words each response through [`AddMessageLocalization`](/asp-net-localization/extensions/add-message-localization), and writes the message key itself, such as `auth.unknown-app`, when no message resolver is registered or it fails. Pass `false` where the application already has an exception handler covering them.
      type: bool
      default: 'true'

returns: The same `IServiceCollection` instance with JWT authentication and authorization services configured.
---

# AddAuth

Registers everything the package needs: the bound [`AuthOptions`](../configuration), JWT bearer authentication, the [host resolver](../services/app-host-resolver), the [token generator](../services/auth-token-generator), the permission authorization behind [`AuthPermissionAttribute`](../attributes/auth-permission-attribute), the [HTTP error response writer](/asp-net-core/extensions/add-http-error-response-writer) and `TimeProvider.System` (these two only when none is registered yet), and, unless `registerExceptionHandler` is `false`, the handler for this package's [exceptions](../exceptions). It replaces any `IAuthorizationPolicyProvider` and `IAuthorizationMiddlewareResultHandler` registered before it, and hands every policy without the `permission:` prefix to the ASP.NET Core default provider. A token's audience is checked as the token is validated whenever a non-empty [`Hosts`](../configuration) mapping is configured, so a token issued for a different app, or one arriving on a host that maps to none, is refused as unauthenticated with a `401`.

## Usage

::: warning
Call `AddAuth` before [`AddExceptionHandling`](/asp-net-core/extensions/add-exception-handling). Its fallback handler answers every exception still unhandled when it runs with a `500`, so a handler registered after it never sees this package's exceptions.
:::

```csharp
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Localization;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAuth(builder.Configuration)
    .AddExceptionHandling();

WebApplication app = builder.Build();

app.UseHttpErrorResponses();
```

## Authorization responses

A request refused by authorization is answered with the standardized [error body](/asp-net-core/records/http-error-response), whether or not the application calls `UseAuthentication` and `UseAuthorization` itself. A missing, invalid, or wrongly scoped token gets `401` with the code `unauthorized`, and an authenticated caller without a required [permission](../attributes/auth-permission-attribute) gets `403` with the code `forbidden`. The description is the [`http-error.401` or `http-error.403`](/asp-net-core/http-error-messages) message, or that key itself when it cannot be resolved, and the `WWW-Authenticate` header of a challenge is kept.

```json
{
    "code": 401,
    "error": "unauthorized",
    "errorDescription": "Authentication is required."
}
```

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddAuth(IConfiguration configuration, bool registerExceptionHandler = true);
```
