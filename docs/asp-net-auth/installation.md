# Installation

Install `AlmightyShogun.AspNet.Auth` in the ASP.NET Core API that validates JWT access tokens, mints them, or protects endpoints with permissions. The package targets `net11.0` and references the ASP.NET Core shared framework.

```sh
dotnet add package AlmightyShogun.AspNet.Auth
```

## Dependencies

### Framework references

- `Microsoft.AspNetCore.App` &mdash; provides the ASP.NET Core authentication, authorization, HTTP, controller, and middleware infrastructure used by the package.

### Package references

- `Microsoft.AspNetCore.Authentication.JwtBearer` `11.0.1` &mdash; provides JWT bearer authentication middleware and token validation options.
- `Microsoft.IdentityModel.Tokens` `8.26.0` &mdash; provides token validation parameters and symmetric signing key types used directly by JWT setup.
- `System.IdentityModel.Tokens.Jwt` `8.26.0` &mdash; provides JWT claim name constants used by the app-audience check.

### Project references

- `AlmightyShogun.Utils` &mdash; provides the validated configuration binding helper the `Auth` section is bound with.
- `AlmightyShogun.AspNet.Core` &mdash; provides the standardized HTTP error response writer and pipeline this package's failures and refused requests are answered through.
- `AlmightyShogun.AspNet.Localization` &mdash; resolves the message shown for each mapped failure, so a rejected request is explained in the caller's language.

## Startup Registration

[`AddAuth`](./extensions/add-auth) turns on JWT bearer authentication and permission authorization from the `Auth` section, and answers a refused request with the standardized error body. Its exception handler resolves messages through [`AddMessageLocalization`](/asp-net-localization/extensions/add-message-localization), and the package's [exceptions](./exceptions) reach the client as JSON only once [`UseHttpErrorResponses`](/asp-net-core/extensions/use-http-error-responses) is in the pipeline.

::: warning
Call `AddAuth` before [`AddExceptionHandling`](/asp-net-core/extensions/add-exception-handling). Its fallback handler answers every exception still unhandled when it runs with a `500`, so a handler registered after it never sees the package's exceptions.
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
