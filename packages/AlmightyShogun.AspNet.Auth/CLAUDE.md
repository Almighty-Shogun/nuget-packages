# AlmightyShogun.AspNet.Auth

Adds JWT bearer authentication, refresh-token cookie helpers and permission-based authorization, scoped per
application by the request host, to ASP.NET Core APIs.

## Rules

- **The configuration section is `Auth`.** Consumers' `appsettings.json` depend on the name, and the error messages
  name its keys (`Auth:DefaultApp`, `Auth:Hosts`, `Auth:Secret`).
- **Keep `AuthOptions.ValidAudiences` internal.** Its getter throws on invalid configuration, and a record's
  `ToString()` reads every public property.
- **`AlmightyShogun.AspNet.Auth.Credentials` builds on this package.** It takes `IOptions<AuthOptions>`,
  `IAppHostResolver` and `IAuthTokenGenerator` and throws `UnknownAppException`: build it after every change to them.
- **`DeleteAuthCookies` uses the same `Path`, `SameSite` and `Secure` as `SetRefreshTokenCookie`.** A browser deletes
  a cookie only when these match.
- **`HttpResponseExtensions` may read `IOptions<AuthOptions>` and `TimeProvider` from `HttpContext.RequestServices`.**
  This is the named exception to the `.claude/rules/csharp.md` rule against run-time lookups: the public extensions
  `SetRefreshTokenCookie` and `DeleteAuthCookies` have no constructor and must both use the configured `SameSite`;
  the cookie expiry follows the registered clock, or `TimeProvider.System` when none is registered.
- **The error codes and message keys in `JwtAuthExceptionMapper` are public contract.** Consumers translate the keys
  in their message files.

## How it works

- Every token carries an audience and every audience is validated. Without `Hosts`, `DefaultApp` is the audience. With
  `Hosts`, the bearer options accept every configured application, and `OnTokenValidated` then requires the audience of
  the application that the request host resolves to, so a token of one application fails on another's host.
- `WebApplication` puts the authorization middleware ahead of `UseHttpErrorResponses` unless the app calls
  `UseAuthorization` itself, so status code pages never see its 401 or 403. `AuthorizationErrorResultHandler`
  therefore writes that body itself, with the same code (`unauthorized`, `forbidden`) and message key
  (`http-error.{status}`) that `UseHttpErrorResponses` writes, so both pipeline orders answer alike.
- `JwtAuthExceptionHandler` returns `false` for any exception the mapper does not know, so a later handler takes it.
  `AddAuth` therefore goes before `AddExceptionHandling`.
